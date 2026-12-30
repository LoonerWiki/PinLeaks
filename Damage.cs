using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PinLeaks
{
    // One gas supply per inflatable, even when a tool hits an attached part.
    sealed class Damage
    {
        public static readonly List<Damage> All = new List<Damage>();
        public readonly List<Hole> Holes = new List<Hole>();
        readonly Dictionary<GameObject,float> contacts = new Dictionary<GameObject,float>();
        public MonoBehaviour Owner { get; private set; }
        public BalloonBodyPhysics Body => Owner as BalloonBodyPhysics;
        TiedBalloon Tied => Owner as TiedBalloon;
        public bool Empty => Body ? Body.FullyDeflated : Tied.Flattened;
        public float Size => Mathf.Clamp((Body ? Body.Radius : Tied.Radius) * .064f, .021f, .05f);
        public int Open {
            get {
                int n = 0;
                foreach (var hole in Holes) if (!hole.Patched) ++n;
                return n;
            }
        }
        public int Rate => Math.Min(4, Open);

        public static Damage Find(MonoBehaviour owner)
        {
            foreach (var set in All) if (ReferenceEquals(set.Owner, owner)) return set;
            return null;
        }

        public static Damage For(MonoBehaviour owner)
        {
            var set = Find(owner);
            if (set == null) All.Add(set = new Damage { Owner = owner });
            return set;
        }

        public static void Remove(MonoBehaviour owner)
        {
            var set = Find(owner);
            if (set != null) All.Remove(set);
        }

        public void Touch(GameObject pin)
        {
            // Physics can report the same pin every step and on several colliders.
            // Leave a repair intact until the inflatable moves off the pin.
            if (!pin) return;
            if (contacts.Count >= 20 && !contacts.ContainsKey(pin)) {
                // The game retires old pins as more are placed.
                foreach (var previous in new List<GameObject>(contacts.Keys))
                    if (!previous) contacts.Remove(previous);
            }
            bool held = contacts.TryGetValue(pin, out float last) && Time.fixedTime - last < .3f;
            contacts[pin] = Time.fixedTime;
            if (held) return;
            var ray = new Ray(pin.transform.position, pin.transform.up);
            Pierce(ray, ray.GetPoint(.08f), null);
        }

        public void Pierce(Ray ray, Vector3 point, Transform part)
        {
            var hole = Body ? Hole.OnBody(Body, ray, point, part) : Hole.OnTied(Tied, ray, point);
            // A second prick through a patch reopens it.
            foreach (var old in Holes) {
                if (Vector3.Distance(old.Point, hole.Point) > Size * 1.3f) continue;
                old.Patched = false;
                return;
            }
            if (Holes.Count >= 16) {
                int sealedHole = Holes.FindIndex(h => h.Patched);
                if (sealedHole < 0) return;
                Holes.RemoveAt(sealedHole);
            }
            Holes.Add(hole);
        }

        public void Tie(TiedBalloon tied)
        {
            foreach (var hole in Holes) hole.AttachTo(tied);
            Owner = tied;
        }

        // Tying replaces the soft body with a rigid snapshot. Scale its drawing
        // and hull together, reducing lift, mass and drag as gas escapes.
        static readonly Action<TiedBalloon,float> setRadius = Setter("Radius"), setContact = Setter("ContactRadius");
        static Action<TiedBalloon,float> Setter(string property) =>
            AccessTools.MethodDelegate<Action<TiedBalloon,float>>(
                AccessTools.PropertySetter(typeof(TiedBalloon), property));
        float remaining = 1;
        public void DrainTied(float seconds, ref float weight, float rubber, ref float drag,
                              ref float major, ref float tube)
        {
            var tied = Tied;
            var rb = tied.Body;
            float fraction = Mathf.Exp(-.7f * seconds * Rate);
            remaining *= fraction;
            float ratio = Mathf.Pow(fraction, 1f / 3);
            tied.transform.localScale *= ratio;
            setRadius(tied, tied.Radius * ratio);
            setContact(tied, tied.ContactRadius * ratio);
            major *= ratio;
            tube *= ratio;
            drag *= ratio * ratio;
            rb.centerOfMass *= ratio;
            rb.mass = Mathf.Max(.002f, Mathf.Lerp(rubber, rb.mass, fraction));
            weight = Mathf.Lerp(rubber, weight, fraction);
            rb.WakeUp();
            if (remaining > .065f) return;

            // Finish on the game's flat, movable vinyl sheet. Flatten sizes
            // the new child collider in world units assuming a unit parent.
            tied.Flatten();
            if (tied.Flattened && tied.Colliders[0] is BoxCollider sheet)
                sheet.size /= tied.transform.localScale.x;
        }
    }
}
