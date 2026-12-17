using UnityEngine;

namespace Mechatronka
{
    public sealed class Emitter
    {
        public const float PitchMin = -19, PitchMax = 72;
        readonly Servo azimuth = new(125, 300, 415, -180, 180, true);
        readonly Servo elevation = new(84, 260, 360, PitchMin, PitchMax, false);
        readonly Transform turntable, trunnion, slide;
        readonly Light flash;
        float recoil;
        public Transform Muzzle { get; }
        public Vector3 DesktopEye => turntable.TransformPoint(new Vector3(1.7f, 3.25f, -4.25f));
        public Vector3 SightPoint => Muzzle.position + Muzzle.forward * 65;
        public float Yaw => azimuth.Position;
        public float Pitch => elevation.Position;

        public Emitter(Foundry f, Vector3 position, float yaw = 0)
        {
            var frame = Foundry.Node("MTR-07 Energizer / fixed foundation", null, position);
            frame.localRotation = Quaternion.Euler(0, yaw, 0);
            var plinth = Foundry.Node("Foundation and stator", frame, Vector3.zero);
            f.Drum("Concrete foot", plinth, f.Concrete, new(0, .12f, 0), new(5, .3f, 5));
            f.Drum("Stator", plinth, f.Dark, new(0, .37f, 0), new(4.25f, .4f, 4.25f));
            f.Drum("Slip-ring", plinth, f.Edge, new(0, .57f, 0), new(3.9f, .115f, 3.9f));
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12;
                var at = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 2.12f;
                f.Drum("Foundation bolt", plinth, f.Edge, at + Vector3.up * .29f, new(.13f, .09f, .13f));
            }
            f.Combine(plinth);
            turntable = Foundry.Node("Azimuth pivot / yaw", frame, new(0, .60f, 0));
            var housing = Foundry.Node("Yoke and electronics", turntable, Vector3.zero);
            f.Drum("Rotating deck", housing, f.Steel, new(0, .14f, 0), new(3.75f, .3f, 3.75f));
            f.Drum("Gear housing", housing, f.Dark, new(0, .33f, -.05f), new(2.5f, .39f, 2.6f));
            foreach (float side in new[] { -1f, 1f })
            {
                var leg = f.Box("Trunnion support", housing, f.Steel, new(side * .93f, .91f, .11f), new(.34f, 1.18f, .96f));
                leg.localRotation = Quaternion.Euler(14, 0, 0);
                f.Box("Warning plate", housing, f.Copper, new(side * .94f, .65f, -.38f), new(.26f, .53f, .05f));
                f.Bar(housing, f.Dark, new(side * 1.39f, .25f, .36f), new(side * .95f, 1.24f, .22f), .15f, true);
                var collar = f.Drum("Bearing", housing, f.Edge, new(side * 1.12f, 1.34f, .19f), new(.65f, .22f, .65f));
                collar.localRotation = Quaternion.Euler(0, 0, 90);
                f.Box("Power converter", housing, f.Dark, new(side * .62f, .53f, -.86f), new(.56f, .49f, .46f));
                for (int j = 0; j < 4; j++)
                    f.Box("Heat sink", housing, f.Edge, new(side * .62f, .42f + .075f * j, -1.104f), new(.44f, .023f, .028f));
            }
            f.Combine(housing);
            trunnion = Foundry.Node("Elevation pivot / pitch", turntable, new(0, 1.34f, .19f));
            slide = Foundry.Node("Emitter / recoil slide", trunnion, Vector3.zero);
            var artwork = Foundry.Node("Emitter assemblies", slide, Vector3.zero);
            var head = f.Lathe("Faceted emitter shroud", new Vector2(-1.07f, .43f), new(-.83f, .61f),
                new(.56f, .62f), new(1.02f, .45f), new(1.58f, .35f), new(2.42f, .27f), new(2.61f, .46f));
            f.Part("Emitter jacket", artwork, head, f.Steel, Vector3.zero, Vector3.one).localRotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60;
                var strut = Foundry.Node("Cooling rail", artwork, Vector3.zero);
                strut.localRotation = Quaternion.Euler(0, 0, a);
                f.Box("Ceramic heat sink", strut, f.Dark, new(0, .48f, .13f), new(.24f, .36f, 1.66f));
                f.Box("Light channel", strut, f.Teal, new(0, .663f, .10f), new(.042f, .018f, .98f));
                f.Box("Ceramic contact", strut, f.Copper, new(0, .45f, .97f), new(.18f, .15f, .13f));
                f.Box("Forward conductor", strut, f.Edge, new(0, .38f, 1.62f), new(.125f, .09f, 1.18f));
            }
            f.Drum("Focus ring", artwork, f.Dark, new(0, 0, 2.57f), new(.97f, .28f, .97f)).localRotation = Quaternion.Euler(90, 0, 0);
            f.Drum("Field aperture", artwork, f.Pulse, new(0, 0, 2.72f), new(.57f, .035f, .57f)).localRotation = Quaternion.Euler(90, 0, 0);
            f.Combine(artwork);
            Muzzle = Foundry.Node("Impulse origin", slide, new(0, 0, 2.78f));
            flash = Foundry.Node("Emitter flash", Muzzle, Vector3.zero).gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = Foundry.Hex(0x8effff);
            flash.range = 8;
            flash.enabled = false;
        }

        public void Kick() => recoil = 1;

        public void Step(float yaw, float pitch, float dt)
        {
            azimuth.Step(yaw, dt);
            elevation.Step(pitch, dt);
            turntable.localRotation = Quaternion.Euler(0, Yaw, 0);
            trunnion.localRotation = Quaternion.Euler(-Pitch, 0, 0);
            recoil = Mathf.MoveTowards(recoil, 0, dt * 6);
            slide.localPosition = new Vector3(0, 0, -recoil * .21f);
            flash.enabled = recoil > .69f;
            flash.intensity = recoil * 2.5f;
        }
    }
}