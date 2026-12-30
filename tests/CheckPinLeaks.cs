using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Loaded only in the test copy.
[BepInPlugin("local.balloonpump.checkpinleaks", "Check Pin Leaks", "1.1.0")]
public sealed class CheckPinLeaks : BaseUnityPlugin
{
    BalloonSimulator sim;
    BalloonBodyPhysics body;
    Camera view;
    Keyboard keyboard;
    Mouse mouse;
    readonly string output = Environment.GetEnvironmentVariable("PIN_LEAK_IMAGES");
    static T Get<T>(object obj, string key) => (T)AccessTools.Field(obj.GetType(), key).GetValue(obj);
    object Call(string method, params object[] args) =>
        AccessTools.Method(typeof(BalloonSimulator), method).Invoke(sim, args);
    float Gas => Get<float>(body, "requestedVolume");
    float Mix => Get<float>(body, "heliumVolume") / Gas;
    Vector2 Aim => view.WorldToScreenPoint(body.Center);
    void KeyPress(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    void Point(Vector2 at, bool down = false) =>
        InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, down));
    void Tool(string name) => Call("SelectTool", Enum.Parse(Get<object>(sim, "selectedTool").GetType(), name));
    void Select(string name)
    {
        var types = Get<BalloonDefinition[]>(sim, "balloonTypes");
        int i = Array.FindIndex(types, d => d.name.Replace("(Clone)", "") == name);
        Check(i >= 0, "Missing " + name);
        Call("SetBalloonChoicesVisible", true);
        Call("SelectBalloonType", i);
        if (Get<int>(sim, "balloonTypeIndex") != i) Call("SelectBalloonType", i);
        Check(body.Definition == types[i], "Selection failed: " + name);
    }
    static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }
    void Intact()
    {
        Check(body.gameObject.activeInHierarchy && !Get<bool>(sim, "isPopped") &&
              !Get<bool>(sim, "balloonPunctured"), "Pin burst or detached " + body.Definition.name);
    }

    void Popped(string source)
    {
        Check(Get<bool>(sim, "isPopped") && !body.gameObject.activeInHierarchy &&
              !Get<bool>(sim, "balloonPunctured") && Get<GameObject>(sim, "shardGroup"),
              source + " did not pop " + body.Definition.name);
        Check(!GameObject.Find("Pin leak/Patch"), source + " created a balloon leak");
    }

    void PlacePinOnBody()
    {
        var ray = view.ScreenPointToRay(Aim);
        Check(body.Raycast(ray, out var hit, out _, out _, out _), "Missed " + body.Definition.name);
        Call("PlaceNeedle", hit - ray.direction * .04f, ray.direction);
        Call("PrickOnPlacedNeedles");
    }

    // Rings and floats with separate heads may have nothing at the center.
    Vector2 AimAtSurface()
    {
        foreach (float y in new[] {0, -.3f, .3f, -.6f, .6f})
        foreach (float x in new[] {0, -.45f, .45f, -.9f, .9f, -1.2f, 1.2f}) {
            Vector2 at = view.WorldToScreenPoint(body.Center +
                body.Radius * (x * view.transform.right + y * view.transform.up));
            Ray ray = view.ScreenPointToRay(at);
            if (body.Raycast(ray, out _, out _, out float distance, out _) &&
                !(bool)Call("BalloonHidden", ray, distance)) return at;
        }
        throw new Exception("Could not find a point on " + body.Definition.name);
    }
    string Status {
        get {
            var panel = GameObject.Find("Pin leak");
            return panel ? panel.GetComponentInChildren<TextMeshProUGUI>().text : "";
        }
    }
    void ClickPatch()
    {
        Canvas.ForceUpdateCanvases();
        var patch = GameObject.Find("Pin leak/Patch");
        Check(patch, "No patch control");
        var p = new PointerEventData(EventSystem.current) { position = patch.transform.position };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(p, hits);
        Check(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, p,
              ExecuteEvents.pointerClickHandler) == patch, "Patch button blocked");
    }
    void Capture(string name, bool close = false)
    {
        if (string.IsNullOrEmpty(output)) return;
        Directory.CreateDirectory(output);
        var canvas = Get<Canvas>(sim, "canvas");
        var mode = canvas.renderMode;
        var camera = canvas.worldCamera;
        var depth = canvas.planeDistance;
        var old = view.targetTexture;
        var position = view.transform.position;
        var rotation = view.transform.rotation;
        var current = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 960, 24);
        var screen = new Texture2D(1280, 960, TextureFormat.RGB24, false);
        try {
            if (close) {
                view.transform.position = body.Center + (position - body.Center).normalized * body.Radius * 3.65f;
                view.transform.LookAt(body.Center);
            }
            view.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = view;
            canvas.planeDistance = view.nearClipPlane + .05f;
            Canvas.ForceUpdateCanvases();
            // The test coroutine renders before LateUpdate. Sync the marks to
            // the current skin so a moving ball can't hide last frame's patch.
            var plugin = Chainloader.PluginInfos["local.balloonpump.pinleaks"].Instance;
            AccessTools.Method(plugin.GetType(), "LateUpdate").Invoke(plugin, null);
            view.Render();
            RenderTexture.active = target;
            screen.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
            File.WriteAllBytes(Path.Combine(output, name + ".png"), screen.EncodeToPNG());
        } finally {
            canvas.renderMode = mode;
            canvas.worldCamera = camera;
            canvas.planeDistance = depth;
            view.targetTexture = old;
            view.transform.SetPositionAndRotation(position, rotation);
            RenderTexture.active = current;
            RenderTexture.ReleaseTemporary(target);
            Destroy(screen);
            Canvas.ForceUpdateCanvases();
        }
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        var test = Run();
        while (true) {
            try {
                if (!test.MoveNext()) break;
            } catch (Exception e) {
                File.WriteAllText("result.txt", "FAIL: " + e + "\n");
                Application.Quit(1);
                yield break;
            }
            yield return test.Current;
        }
        File.WriteAllText("result.txt", "PASS: inflatable leaks and repairs, normal balloon pops, tied targets, placed pins and overinflation.\n");
        Application.Quit();
    }

    IEnumerator Run()
    {
        while (!(sim = FindAnyObjectByType<BalloonSimulator>()) || (bool)Call("get_IsLoading")) yield return null;
        Time.captureFramerate = 30;
        view = Get<Camera>(sim, "simulationCamera");
        body = Get<BalloonBodyPhysics>(sim, "balloonPhysics");
        PlayerPrefs.SetInt("Balloon.ControlsHintShown", 1);
        mouse = InputSystem.AddDevice<Mouse>();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse.MakeCurrent();
        keyboard.MakeCurrent();
        var types = Get<BalloonDefinition[]>(sim, "balloonTypes");
        Logger.LogInfo("Stock " + body.Definition.name + " / vinyl: " +
            string.Join(", ", types.Where(d => d.punctures).Select(d => d.name)));
        Select("BeachBall");
        Tool("Needle");
        body.Pump(4, false);
        body.Pump(1, true);
        yield return new WaitForSeconds(.8f);
        Intact();
        var point = Aim;
        Logger.LogInfo($"Camera {view.transform.position}, balloon {body.Center}, aim {point}, " +
                       $"gas {Gas}, fill {body.Fill}, radius {body.Radius}");
        var before = Gas;
        var mix = Mix;
        Point(point, true);
        yield return null;
        Point(new Vector2(200, 200));
        yield return new WaitForSeconds(.3f);
        Intact();
        Check(Gas < before && Gas > before * .85f, "Mouse did not start a gradual leak: " + Gas);
        Check(Mathf.Abs(Mix - mix) < .00001f, "Leak changed the gas mixture");
        Check(Status == "Air leak", "Missing repair prompt: " + Status);
        var fx = GameObject.Find("Pin Leaks effects");
        var mesh = fx.GetComponent<MeshFilter>().sharedMesh;
        var renderer = fx.GetComponent<MeshRenderer>();
        Logger.LogInfo($"Drawing {mesh.vertexCount} vertices with {renderer.sharedMaterial.shader.name}");
        Check(renderer.enabled && renderer.sharedMaterial.shader.isSupported &&
              mesh.vertexCount == 20, "Missing hole or whiffs");
        var air = mesh.vertices[12];
        Capture("leak");
        Capture("leak-close", true);
        yield return new WaitForSeconds(.2f);
        Check((mesh.vertices[12] - air).magnitude > .01f, "Air is stationary");
        KeyPress(Key.P);
        yield return null;
        KeyPress();
        float sealedGas = Gas;
        yield return new WaitForSeconds(.25f);
        Check(Status == "Patched" && Gas == sealedGas && mesh.vertexCount == 4, "P did not patch the hole");
        Capture("patch", true);
        body.Pump(1, false);
        Check(Gas > sealedGas, "Could not reinflate");
        Logger.LogInfo($"Mouse, helium, whiffs and P: {before:F5} to {sealedGas:F5}, pumped to {Gas:F5}");

        // Keyboard and right-click tool use share a raycast with the touch action.
        yield return new WaitForSeconds(.4f);
        Call("UseToolAt", Aim);
        yield return new WaitForSeconds(.12f);
        Intact();
        Check(Status == "Air leak", "Tool action missed");
        ClickPatch();
        sealedGas = Gas;
        yield return new WaitForSeconds(.2f);
        Check(Gas == sealedGas && Status == "Patched", "Button did not seal");
        Call("ResetGame");
        yield return new WaitForSeconds(.25f);
        Check(!renderer.enabled, "Fresh beach ball inherited a repair");

        // The stock vinyl path normally detaches the hose and empties the whole toy.
        body.Pump(5, false);
        yield return new WaitForSeconds(.65f);
        Check(body.Definition.punctures && Get<object>(sim, "selectedTool").ToString() == "Needle",
              "Beach ball setup failed");
        before = Gas;
        Vector2 left = view.WorldToScreenPoint(body.Center - view.transform.right * (body.Radius * .34f));
        Vector2 right = view.WorldToScreenPoint(body.Center + view.transform.right * (body.Radius * .34f));
        Call("UseToolAt", left);
        Call("UseToolAt", right);
        Point(left);
        yield return new WaitForSeconds(.2f);
        Intact();
        Check(Status == "2 leaks" && Gas < before, "Two vinyl holes: " + Status);
        Capture("beach", true);
        KeyPress(Key.P);
        yield return null;
        KeyPress();
        Point(new Vector2(128, 154));
        before = Gas;
        yield return new WaitForSeconds(.2f);
        Check(Status == "Air leak" && Gas < before && mesh.vertexCount == 24, "One repair sealed both");
        Capture("beach-partial", true);
        Logger.LogInfo($"Vinyl: {before:F4} to {Gas:F4} with one of two holes patched");
        Call("TieBalloon");
        var tied = Get<List<TiedBalloon>>(sim, "tiedBalloons").Single();
        float radius = tied.Radius;
        yield return new WaitForSeconds(1f);
        Check(tied && !tied.Flattened && tied.Radius < radius && tied.Radius > radius * .9f &&
              Status == "Air leak", "Tying lost the hole or burst the ball");
        ClickPatch();
        radius = tied.Radius;
        yield return new WaitForSeconds(.3f);
        Check(tied.Radius == radius && Status == "Patched", "Tied repair failed");
        Vector2 target = view.WorldToScreenPoint(tied.Center);
        Call("UseToolAt", target);
        yield return new WaitForSeconds(.3f);
        Check(tied && !tied.Flattened && tied.Radius < radius && Status == "Air leak", "Tied tool hit failed");
        Capture("tied");
        ClickPatch();
        radius = tied.Radius;
        yield return new WaitForSeconds(.2f);
        target = view.WorldToScreenPoint(tied.Center);
        Point(target, true);
        yield return null;
        Point(new Vector2(200, 200));
        yield return new WaitForSeconds(.25f);
        Check(tied && !tied.Flattened && tied.Radius < radius, "Tied left click failed at " + target);
        Call("ResetGame");
        var settings = Chainloader.PluginInfos["local.balloonpump.pinleaks"].Instance.Config;
        settings["Leaks", "ValveFraction"].BoxedValue = 1f;
        before = Gas;
        yield return new WaitForSeconds(4.4f);
        Check(Gas == before && tied && tied.Flattened && tied.Colliders.Single() is BoxCollider,
              "Tied deflation did not finish independently");
        Call("CleanUp");
        yield return null;
        yield return null;
        Check(!tied && !renderer.enabled && Status == "", "Clean Up left a tied hole");
        Logger.LogInfo("Tied leak, patch, new pin, flattening and cleanup passed");

        body.Pump(4, false);
        yield return new WaitForSeconds(.65f);
        PlacePinOnBody();
        for (int i = 0; i < 4; ++i) Call("PrickOnPlacedNeedles");
        before = Gas;
        yield return new WaitForSeconds(.12f);
        Check(Gas < before && Status == "Air leak", "Placed pin: " + Status);
        Intact();
        Time.timeScale = 0;
        before = Gas;
        yield return null;
        yield return null;
        Check(before == Gas && Status == "", "Paused leak advanced");
        Time.timeScale = 1;
        Call("ClearPlacedNeedles");
        float originalRadius = body.Radius;
        Time.captureFramerate = 10;
        for (int i = 0; i < 110 && !body.FullyDeflated; ++i) yield return null;
        Time.captureFramerate = 30;
        yield return new WaitForSeconds(.3f);
        Intact();
        Check(body.FullyDeflated && body.Radius < originalRadius && Status == "Air leak" &&
              mesh.vertexCount <= 4, "Deflation did not shrink the toy and stop the whiffs");
        Logger.LogInfo($"Drained on hose: radius {originalRadius:F2} to {body.Radius:F2} m");
        body.Pump(2, false);
        before = Gas;
        yield return new WaitForSeconds(.25f);
        Check(Gas < before, "Hole sealed itself when empty");
        ClickPatch();
        before = Gas;
        yield return new WaitForSeconds(.25f);
        Check(Gas == before, "Placed leak resisted repair");
        Logger.LogInfo("Placed pin, pause, empty and refill passed");
        settings["Leaks", "ValveFraction"].BoxedValue = .2f;

        foreach (var def in types) {
            string name = def.name.Replace("(Clone)", "");
            bool swan = name == "Swan" || name == "Stretching Swan";
            if (!def.punctures && !swan) continue;
            if (name == "BeachBall") continue;
            Select(name);
            body.Pump(4, false);
            yield return new WaitForSeconds(.55f);
            before = Gas;
            Call("UseToolAt", AimAtSurface());
            yield return new WaitForSeconds(.15f);
            Intact();
            Check(Status == "Air leak" && Gas < before, "No leak: " + name);
            Check(renderer.enabled && mesh.vertexCount == 20, "No visible whiffs: " + name);
            if (name == "Flamingo" || swan) Capture(name, true);
            ClickPatch();
            before = Gas;
            yield return new WaitForSeconds(.1f);
            Check(Gas == before, "Leaked after patching " + name);
            Logger.LogInfo($"Pin and repair: {name}");
            if (!swan) continue;
            Call("ResetGame");
            body.Pump(3, false);
            yield return new WaitForSeconds(.45f);
            Call("TieBalloon");
            tied = Get<List<TiedBalloon>>(sim, "tiedBalloons").Single();
            yield return new WaitForSeconds(1f);
            radius = tied.Radius;
            Call("UseToolAt", (Vector2)view.WorldToScreenPoint(tied.Center));
            yield return new WaitForSeconds(.2f);
            Check(tied && tied.Radius < radius && Status == "Air leak", "Tied float popped: " + name);
            Call("CleanUp");
            yield return null;
        }

        // Balloons must still go through the game's own pop methods.
        Select("Round");
        body.Pump(4, false);
        yield return new WaitForSeconds(.55f);
        Point(Aim, true);
        yield return null;
        Point(new Vector2(200, 200));
        yield return new WaitForSecondsRealtime(.15f);
        Popped("Left click");
        Check(!renderer.enabled, "Balloon displayed whiffs");
        Call("ResetGame");
        body.Pump(4, false);
        yield return new WaitForSeconds(.55f);
        PlacePinOnBody();
        Call("ClearPlacedNeedles");
        Popped("Placed pin");
        Call("ResetGame");
        body.Pump(4, false);
        yield return new WaitForSeconds(.55f);
        Call("TieBalloon");
        tied = Get<List<TiedBalloon>>(sim, "tiedBalloons").Single();
        yield return new WaitForSeconds(1f);
        Call("UseToolAt", (Vector2)view.WorldToScreenPoint(tied.Center));
        yield return new WaitForSecondsRealtime(.25f);
        Check(!tied && Get<List<GameObject>>(sim, "tiedPops").Count > 0 && Status == "",
              "Tied balloon did not pop normally");
        Call("CleanUp");
        Logger.LogInfo("Round balloon: left click, placed pin and tied pop passed");

        foreach (string name in new[] {"Heart", "Heart neck balloon Realistic", "Pip", "Eleanor Plus"}) {
            if (!types.Any(d => d.name.Replace("(Clone)", "") == name)) continue;
            Select(name);
            body.Pump(4, false);
            yield return new WaitForSeconds(.55f);
            Call("UseToolAt", AimAtSurface());
            yield return new WaitForSecondsRealtime(.15f);
            Popped("Needle tool");
            Logger.LogInfo($"Normal pin pop: {name}");
        }
        Select("Round");
        body.Pump(4, false);
        yield return new WaitForSeconds(.55f);
        Tool("MagicWand");
        Call("UseToolAt", Aim);
        Check(body.IsEnchanted, "Wand intercepted");
        Tool("Needle");
        Call("UseToolAt", Aim);
        yield return new WaitForSeconds(.2f);
        Popped("Needle after magic wand");
        Call("ResetGame");
        body.Pump(2000, false);
        yield return new WaitForSecondsRealtime(.25f);
        Check(Get<bool>(sim, "isPopped") && !body.gameObject.activeInHierarchy && !renderer.enabled,
              "Natural burst intercepted");
    }
}
