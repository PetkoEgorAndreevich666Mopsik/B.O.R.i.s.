using System.Collections.Generic;
using UnityEngine;
using static BORis.FirstArrival.Coat;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // The shell, colliders, moving leaf, contacts and thresholds still belong
        // to CoastalWorkshop. All measurements below use its corridor floor datum.
        Material interiorEnamel;
        Texture2D enamelTiles, lampTiles;
        readonly List<Mesh> interiorMeshes = new();
        Transform slidingGlimpseLeft, slidingGlimpseRight, doorLever;
        WorkshopDoor swingDoor;

        // The grille, rub rail and its bolt heads travel with the steel leaf.
        // All of them fit inside the slot, from z = .862 to .991 in the cabin.
        const float GateTrack = .962f;
        const float GateJamb = .788f;
        static Vector3 GatePosition(int side, float travel) =>
            new(side * Mathf.Lerp(.466f, 1.334f, travel), 1.17f, GateTrack);

        void PrepareInterior()
        {
            swingDoor = session.Opening.EntryDoor;
            var portal = swingDoor.transform.parent;
            var hall = portal.parent.Find("Freight lift and corridor");
            foreach (Transform child in hall)
            {
                if (child.TryGetComponent<Renderer>(out var old)) old.enabled = false;
                if (child.TryGetComponent<Light>(out var pool)) pool.enabled = false;
                if (child.name == "Lift jamb" && child.TryGetComponent<BoxCollider>(out var jamb))
                {
                    // Keep the eye clear of the return when hugging the jamb.
                    float width = 2 * (Mathf.Abs(child.localPosition.x) - GateJamb);
                    jamb.size = new(width / child.localScale.x, jamb.size.y, .338f / child.localScale.z);
                }
            }
            foreach (var old in portal.GetComponentsInChildren<MeshRenderer>()) old.enabled = false;
            portal.parent.Find("Stencil workshop").gameObject.SetActive(false);
            session.Opening.transform.Find("Door locator").gameObject.SetActive(false);

            Glazes();
            Cabin(hall);
            slidingGlimpseLeft = Gate(leftDoor, -1);
            slidingGlimpseRight = Gate(rightDoor, 1);
            Passage(hall);
            Entrance(hall);
        }

        void UpdateInterior()
        {
            if (swingDoor == null) return;
            if (DoorSlide < 1)
            {
                // Shaft lights rise through the wired glass. RideSeconds is
                // integrated motor speed, so reflections brake with the cabin.
                float offset = Mathf.Repeat(RideSeconds * 1.63f + .15f, 2.17f);
                slidingGlimpseLeft.gameObject.SetActive(offset < .62f);
                slidingGlimpseRight.gameObject.SetActive(offset < .62f);
                slidingGlimpseLeft.localPosition = new(.054f, offset + .035f, -.05f);
                slidingGlimpseRight.localPosition = new(-.054f, offset + .035f, -.05f);
            }
            float angle = Mathf.Sin(Mathf.Clamp01(swingDoor.OpenFraction * 3) * Mathf.PI);
            doorLever.localRotation = Quaternion.Euler(0, 0, -17 * angle);
        }

        void DisposeInterior()
        {
            foreach (var mesh in interiorMeshes) Destroy(mesh);
            if (enamelTiles != null) Destroy(enamelTiles);
            if (lampTiles != null) Destroy(lampTiles);
        }

        static void WarmPool(Transform parent, Vector3 where, float power, float range, Vector3 cone = default)
        {
            var light = Group("Tungsten", parent, where).gameObject.AddComponent<Light>();
            light.range = range;
            light.intensity = power;
            light.color = new(1f, .785f, .55f);
            light.type = cone == default ? LightType.Point : LightType.Spot;
            if (cone == default) return;
            light.transform.localRotation = Quaternion.LookRotation(cone, Vector3.forward);
            light.spotAngle = 102;
            light.innerSpotAngle = 48;
        }

        static void Mark(Transform parent, string value, Vector3 point, float width, bool lit = false)
        {
            var tag = Sign(parent, value, point, width, lit ? new(1, .795f, .49f) : new(.126f, .071f, .039f));
            tag.GetComponentInChildren<UnityEngine.UI.Text>().fontStyle = FontStyle.Bold;
        }

        void Cabin(Transform hall)
        {
            var car = Group("Lift cabin", hall, new(0, 0, -5.8f));
            var m = new Mould();
            m.Panel(0, 1.42f, -1.34f, 2.66f, 2.91f, .072f, Cream);
            m.Panel(0, .55f, -1.293f, 2.66f, 1.1f, .033f, Lacquer);
            m.Panel(0, 2.853f, -.22f, 2.65f, .08f, 2.23f, Iron);
            m.Panel(0, 2.608f, .795f, 2.65f, .54f, .068f, Lacquer);
            m.Panel(0, 2.266f, .779f, 1.94f, .168f, .107f, Jade, .05f);
            m.Panel(0, 2.173f, .801f, 1.71f, .065f, .044f, Iron, .012f);
            m.Panel(0, 2.444f, .919f, 3.72f, .038f, .227f, Iron);
            m.Panel(0, 2.284f, 1.047f, 1.94f, .302f, .071f, Jade, .036f);
            m.Panel(0, .001f, -.24f, 2.69f, .016f, 2.23f, Rubber);
            for (int x = -3; x < 3; x++)
            for (int z = -3; z < 2; z++)
                m.Panel((x + .5f) * .44f, .009f, (z + .5f) * .416f - .055f, .44f, .004f, .416f, Grip);
            m.Panel(0, .011f, .745f, 1.89f, .013f, .232f, Rubber);
            for (int i = -5; i <= 5; i++)
                m.Panel(i * .157f, .017f, .745f, .076f, .005f, .237f, Ochre, 0, Quaternion.Euler(0, 23, 0));
            for (int i = 0; i < 3; i++)
                m.Panel(0, .013f, .877f + .065f * i, 1.815f, .016f, .049f, Alloy);
            for (int side = -1; side <= 1; side += 2)
            {
                var turn = Quaternion.Euler(0, side * 90, 0);
                m.Panel(side * 1.327f, 1.41f, -.236f, 2.175f, 2.9f, .064f, Linen, 0, turn);
                m.Panel(side * 1.29f, .587f, -.236f, 2.174f, 1.174f, .059f, Lacquer, 0, turn);
                m.Panel(side * 1.26f, .098f, -.236f, 2.174f, .196f, .055f, Jade, 0, turn);
                m.Panel(side * 1.272f, 1.184f, -.236f, 2.174f, .026f, .048f, Alloy, 0, turn);
                m.Panel(side * 1.238f, 2.704f, -.236f, 2.174f, .143f, .16f, Iron, 0, turn);
                for (int i = 0; i < 3; i++)
                {
                    float z = -.948f + i * .756f;
                    m.Panel(side * 1.288f, 1.937f, z, .069f, 1.49f, .039f, Alloy, 0, turn);
                    for (int j = 0; j < 5; j++)
                        m.Tube(new(side * 1.27f, 1.31f + j * .309f, z),
                            new(side * 1.257f, 1.31f + j * .309f, z), .016f, Alloy, 6);
                    m.Panel(side * 1.245f, .961f, z, .076f, .23f, .06f, Iron, .015f, turn);
                    m.Tube(new(side * 1.26f, 1.031f, z), new(side * 1.186f, 1.031f, z), .043f, Iron);
                    m.Tube(new(side * 1.186f, 1.031f, z - .034f), new(side * 1.186f, 1.031f, z + .034f), .062f, Iron);
                }
                m.Tube(new(side * 1.186f, 1.031f, -1.29f), new(side * 1.186f, 1.031f, .813f), .046f, Brass, 16);
                GatePocket(m, side);
                m.Stud(.879f * side, 2.26f, .718f, .039f, Bronze);
                var ceiling = Quaternion.Euler(90, 0, 0);
                m.Panel(side * .962f, 2.765f, -.174f, .308f, 1.751f, .118f, Iron, .129f, ceiling);
                m.Panel(side * .962f, 2.7f, -.174f, .242f, 1.635f, .053f, Bronze, .106f, ceiling);
                for (int k = -1; k <= 1; k += 2)
                    m.Panel(side * .962f + k * .048f, 2.666f, -.174f, .073f, 1.546f, .042f, Bulb, .035f, ceiling);
                WarmPool(car, new(side * .609f, 2.286f, -.37f), 1.72f, 3.48f);
            }

            // The dial is recessed into the arch, behind the movable pointer.
            m.Dial(2.269f, .752f, .448f, Iron);
            m.Dial(2.269f, .731f, .412f, Bronze);
            m.Dial(2.269f, .71f, .39f, Honey);
            for (int i = -3; i <= 3; i++)
            {
                float a = i * 23.5f;
                var turn = Quaternion.Euler(0, 0, a);
                var p = turn * Vector3.up * .32f;
                if (i % 2 != 0)
                    m.Panel(p.x, 2.276f + p.y, .694f, .011f, .054f, .008f, Iron, 0, turn);
                else
                    Mark(car, i > 0 ? "A" : i == 0 ? "B" : "C", new(p.x * .91f, 2.276f + p.y * .91f, .697f), .492f);
            }
            m.Panel(1.104f, 1.535f, .779f, .231f, .639f, .068f, Bronze, .023f);
            for (int row = -1; row <= 1; row += 2)
            for (int side = -1; side <= 1; side += 2)
                m.Stud(1.104f + .084f * side, 1.535f + .28f * row, .742f, .014f, Brass, 6);
            for (int i = 0; i < 3; i++)
            {
                float y = 1.714f - .18f * i;
                m.Stud(1.104f, y, .731f, .078f, Iron, 20);
                m.Stud(1.104f, y, .707f, .061f, i == 2 ? Honey : Sand, 20);
                Mark(car, i == 0 ? "A" : i == 1 ? "B" : "C", new(1.104f, y, .687f), .277f);
            }
            m.Bake(this, car);

            var pin = new Mould();
            pin.Tube(new(0, 0, 0), new(0, .19f, 0), .039f, Dark, 8, .011f);
            pin.Stud(0, 0, -.018f, .052f, Bronze, 12);
            pin.Stud(0, 0, -.035f, .031f, Dark);
            pin.Bake(this, needle);
        }

        static void GatePocket(Mould m, int side)
        {
            // Separate faces toward the car and the landing, with a closed
            // end beyond the outermost edge of the fully retracted leaf.
            m.Panel(side * 1.337f, 1.4f, .816f, 1.06f, 2.82f, .042f, Lacquer);
            m.Panel(side * 1.337f, 1.4f, 1.039f, 1.06f, 2.82f, .048f, Lacquer);
            m.Panel(side * 1.848f, 1.214f, .924f, .045f, 2.43f, .231f, Iron);
            m.Panel(side * 1.337f, .007f, .924f, 1.06f, .022f, .227f, Iron);
            m.Panel(side * .89f, 1.127f, .789f, .132f, 2.254f, .092f, Jade);
            m.Panel(side * .89f, 1.127f, 1.052f, .132f, 2.254f, .091f, Jade);
            m.Panel(side * .799f, 2.162f, .81f, .165f, .106f, .063f, Jade, 0,
                Quaternion.Euler(0, 0, -45 * side));
            m.Panel(side * (GateJamb + .022f), 1.099f, .817f, .044f, 2.198f, .048f, Iron);
            m.Panel(side * (GateJamb + .022f), 1.099f, 1.037f, .044f, 2.198f, .063f, Iron);
            // A recessed brush seal blocks a view down the track from the sill.
            m.Panel(side * .841f, 1.215f, .921f, .025f, 2.43f, .214f, Dark);
        }

        Transform Gate(Transform leaf, int side)
        {
            var m = new Mould();
            float x = -.054f * side;
            m.Panel(0, 0, 0, .931f, 2.38f, .045f, Iron);
            m.Panel(0, 0, -.004f, .922f, 2.377f, .065f, Cream, .013f);
            m.Panel(x, -.483f, -.059f, .641f, .12f, .053f, Iron, .024f);
            m.Panel(x, .346f, -.038f, .224f, .782f, .014f, Alloy, .097f);
            m.Panel(x, .346f, -.046f, .197f, .754f, .005f, Dark, .085f);
            for (int j = -1; j <= 1; j += 2)
            {
                m.Stud(x + j * .265f, -.483f, -.091f, .021f, Bronze);
                for (int k = -5; k <= 5; k++)
                {
                    float mid = .346f + k * .073f;
                    float lo = Mathf.Max(-.095f, .016f - mid), hi = Mathf.Min(.095f, .676f - mid);
                    m.Tube(new(x + lo * j, mid + lo, -.059f), new(x + hi * j, mid + hi, -.059f), .0031f, Alloy, 4);
                }
            }
            m.Bake(this, leaf);
            var glimpse = Group("Shaft lamp", leaf, Vector3.zero);
            var light = new Mould();
            light.Panel(0, 0, 0, .149f, .024f, .002f, MutedLight, .006f);
            light.Bake(this, glimpse);
            return glimpse;
        }

        void Passage(Transform hall)
        {
            var m = new Mould();
            m.Panel(0, 2.903f, -2.43f, 2.65f, .115f, 4.74f, Slate);
            m.Panel(0, -.007f, -2.43f, 2.66f, .017f, 4.71f, Dark);
            for (int i = 0; i < 5; i++)
            for (int j = 0; j < 8; j++)
            {
                var tile = (Coat)((int)Stone + (i + j * j) % 3);
                m.Panel((i - 2) * .525f, .003f, -.535f - .56f * j, .518f, .009f, .554f, tile);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var rotation = Quaternion.Euler(0, side * 90, 0);
                m.Panel(side * 1.334f, 1.4f, -2.474f, 4.583f, 2.9f, .055f, Iron, 0, rotation);
                m.Panel(side * 1.309f, .445f, -2.474f, 4.58f, .89f, .079f, Slate, 0, rotation);
                m.Panel(side * 1.275f, .076f, -2.474f, 4.58f, .152f, .075f, Iron, 0, rotation);
                m.Panel(side * 1.306f, .947f, -2.474f, 4.58f, .115f, .079f, Ochre, 0, rotation);
                for (int row = 0; row < 8; row++)
                for (int col = 0; col < 10; col++)
                {
                    float a = -.2f - (col - .5f * (row % 2)) * .504f;
                    float start = Mathf.Min(a, -.2f);
                    float end = Mathf.Max(a - .504f, -4.739f);
                    if (start - end < .09f) continue;
                    var coat = (Coat)((int)Tile + (col * 7 + row * row) % 3);
                    m.Panel(side * 1.307f, 1.123f + .236f * row, (start + end) * .5f,
                        start - end - .005f, .23f, .067f, coat, .009f, rotation);
                }
                m.Panel(side * 1.225f, 1.405f, -4.639f, .142f, 2.845f, .14f, Iron);
                m.Panel(side * 1.235f, 1.405f, -1.577f, .074f, 2.845f, .092f, Iron);
                for (int j = 0; j < 2; j++)
                {
                    float x = side * (1.074f - .165f * j);
                    m.Tube(new(x, 2.65f, -4.774f), new(x, 2.65f, -.204f), .054f, j == 0 ? Pipe : Bronze);
                    for (int k = 0; k < 3; k++)
                    {
                        float z = -1.03f - k * 1.686f;
                        m.Tube(new(x, 2.65f, z), new(x, 2.65f, z - .045f), .068f, Iron);
                        m.Panel(x, 2.756f, z - .023f, .027f, .186f, .039f, Iron);
                    }
                }
            }
            m.Panel(0, 2.654f, -4.84f, 2.631f, .424f, .24f, Iron);
            m.Panel(0, 2.778f, -1.577f, 2.52f, .151f, .135f, Iron);
            m.Panel(0, 2.778f, -3.505f, 2.52f, .151f, .135f, Iron);

            // Follow a single stepped steam line up the left wall.
            Vector3[] run =
            {
                new(-1.145f, 1.426f, -4.768f), new(-1.145f, 1.426f, -3.175f),
                new(-1.145f, 1.99f, -3.175f), new(-1.145f, 1.99f, -.985f),
                new(-1.145f, 2.621f, -.985f)
            };
            for (int i = 1; i < run.Length; i++)
            {
                Vector3 a = run[i - 1], b = run[i], axis = (b - a).normalized;
                m.Tube(a - axis * .029f, b + axis * .029f, .054f, Pipe, 12);
                foreach (float t in new[] { .102f, .851f })
                {
                    var p = Vector3.Lerp(a, b, t);
                    m.Tube(p, p + axis * .066f, .077f, Iron, 10);
                    m.Tube(p, p + axis * .012f, .08f, Bronze, 10);
                    m.Tube(p, p + Vector3.left * .151f, .033f, Pipe);
                    m.Tube(p + Vector3.right * .073f, p + Vector3.right * .086f, .013f, Bronze, 6);
                }
            }

            var sideboard = Group("Sorting drawers", hall, new(-1.083f, 0, -2.283f));
            sideboard.localRotation = Quaternion.Euler(0, -90, 0);
            var drawers = new Mould();
            drawers.Panel(0, .365f, 0, .861f, .723f, .36f, Iron, .02f);
            drawers.Panel(0, .741f, 0, .908f, .063f, .409f, Jade, .018f);
            for (int i = 0; i < 2; i++)
            for (int j = 0; j < 3; j++)
            {
                float x = i * .415f - .2075f, y = .195f + .204f * j;
                drawers.Panel(x, y, -.192f, .404f, .192f, .039f, Lacquer, .011f);
                drawers.Panel(x, y + .016f, -.239f, .167f, .026f, .056f, Bronze, .008f);
            }
            for (int i = 0; i < 8; i++)
                drawers.Panel(-.182f, .779f + .011f * i, 0, .349f, .01f, .216f, i % 3 == 1 ? Sand : Cream, 0,
                    Quaternion.Euler(0, 8 * Mathf.Sin(i * 35), 0));
            drawers.Panel(-.179f, .862f, 0, .014f, .009f, .229f, Cord);
            drawers.Panel(-.179f, .815f, -.116f, .014f, .101f, .01f, Cord);
            var letter = Quaternion.Euler(-18, 0, 0);
            drawers.Panel(.176f, .871f, .061f, .334f, .211f, .024f, Bronze, .015f, letter);
            drawers.Panel(.176f, .866f, .044f, .312f, .195f, .014f, Cream, .01f, letter);
            for (int i = -1; i <= 1; i += 2)
                drawers.Tube(new(.176f, .85f, .03f), new(.176f + i * .143f, .946f, .005f), .003f, Bronze, 4);
            drawers.Panel(.28f, .914f, .016f, .042f, .042f, .007f, Cord, 0, letter);
            drawers.Panel(.163f, .78f, -.051f, .296f, .014f, .153f, Cream, 0, Quaternion.Euler(0, 9, 0));
            drawers.Bake(this, sideboard);
            var cabinetBody = sideboard.gameObject.AddComponent<BoxCollider>();
            cabinetBody.size = new(.9f, .795f, .429f);
            cabinetBody.center = new(0, .399f, -.017f);

            for (int i = 0; i < 2; i++)
            {
                float z = -.86f - 2.07f * i, x = -.645f + i * .454f;
                Vector3 p = new(x, 2.323f, z);
                m.Tube(p + Vector3.up * .142f, p + Vector3.up * .563f, .023f, Iron);
                m.Tube(p + Vector3.up * .12f, p + Vector3.up * .208f, .071f, Iron);
                m.Tube(p, p + Vector3.up * .138f, .26f, Pipe, 20, .112f);
                m.Tube(p, p + Vector3.up * .039f, .269f, Iron, 20);
                m.Tube(p - Vector3.up * .007f, p, .239f, Honey, 20);
                m.Tube(p - Vector3.up * .082f, p, .044f, Bulb, 14, .085f);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 radial = Quaternion.Euler(0, 90 * k + 22, 0) * Vector3.forward;
                    m.Tube(p + .182f * radial, p - Vector3.up * .121f, .006f, Iron, 5);
                }
                WarmPool(hall, p - Vector3.up * .113f, 3.81f, 3.534f, new(0, -1, .09f));
            }
            // Diffuse return off the glazed tiles keeps the overhead pipes,
            // mail and first step legible between the two pools of light.
            WarmPool(hall, new(0, 1.912f, -2.059f), 1.07f, 3.227f);
            m.Bake(this, Group("Service corridor", hall, Vector3.zero));
        }

        void Entrance(Transform hall)
        {
            var m = new Mould();
            for (int i = -1; i <= 1; i += 2)
            {
                m.Panel(1.037f * i, 1.414f, -.215f, .676f, 2.851f, .027f, Sand);
                m.Panel(1.044f * i, .452f, -.229f, .666f, .896f, .029f, Slate);
                m.Panel(1.044f * i, .947f, -.23f, .666f, .115f, .03f, Ochre);
                m.Panel(1.044f * i, .081f, -.252f, .666f, .16f, .035f, Iron);
                m.Panel(.738f * i, 1.197f, -.128f, .12f, 2.391f, .306f, Jade, .024f);
                m.Panel(.734f * i, 2.286f, -.243f, .124f, .195f, .08f, Jade, .039f);
                m.Panel(.691f * i, 1.189f, -.276f, .019f, 2.337f, .028f, Iron);
                for (int row = 0; row < 8; row++)
                    m.Panel(1.05f * i, 1.007f + .236f * row, -.232f, .63f, .008f, .008f, Alloy);
            }
            m.Panel(-.739f, .947f, -.289f, .121f, .104f, .013f, Ochre);
            m.Panel(-.682f, .947f, -.217f, .01f, .104f, .148f, Ochre);
            m.Panel(0, 2.346f, -.129f, 1.58f, .139f, .306f, Jade, .041f);
            m.Panel(0, 2.614f, -.207f, 1.45f, .479f, .041f, Sand);
            m.Panel(0, 2.484f, -.348f, .48f, .127f, .221f, Iron, .029f);
            m.Panel(0, 2.42f, -.376f, .408f, .024f, .16f, Bulb, .008f);
            WarmPool(hall, new(0, 2.395f, -.497f), 1.72f, 2.721f, new(0, -1, .355f));
            m.Panel(-1.024f, 1.594f, -.251f, .384f, .247f, .038f, Sand, .014f);
            foreach (int i in new[] { -1, 1 })
            foreach (int j in new[] { -1, 1 })
                m.Stud(-1.024f + i * .16f, 1.594f + j * .098f, -.278f, .013f, Bronze, 6);
            for (int i = 0; i < 2; i++)
            {
                float y = .394f + i * 1.464f;
                m.Tube(new(.671f, y, -.184f), new(.671f, y + .27f, -.184f), .048f, Bronze, 12);
                for (int j = 0; j < 3; j++)
                    m.Tube(new(.671f, y + .09f * j, -.184f), new(.671f, y + .09f * j + .012f, -.184f), .051f, Iron);
            }
            m.Bake(this, Group("Workshop jambs", hall, Vector3.zero));

            // Model the face in XY and rotate it onto the original hinged leaf.
            var face = Group("C-07 steelwork", swingDoor.transform, new(0, 0, .678f));
            face.localRotation = Quaternion.Euler(0, 90, 0);
            var leaf = new Mould();
            leaf.Panel(0, 1.156f, 0, 1.35f, 2.272f, .081f, Jade, .046f);
            leaf.Panel(0, 1.156f, -.038f, 1.196f, 2.105f, .022f, Iron, .034f);
            leaf.Panel(0, 1.156f, -.044f, 1.172f, 2.076f, .018f, Lacquer, .025f);
            leaf.Panel(0, 1.156f, .041f, 1.192f, 2.104f, .018f, Lacquer, .03f);
            for (int i = 0; i < 7; i++)
            for (int side = -1; side <= 1; side += 2)
                leaf.Stud(side * .628f, .096f + i * .353f, -.046f, .012f, Bronze, 6);
            Mark(face, "C-07", new(0, 1.79f, -.06f), 1.206f, true);

            const float latch = -.481f;
            leaf.Panel(-.643f, .947f, -.055f, .064f, .104f, .011f, Ochre);
            leaf.Panel(-.599f, 1.012f, -.056f, .155f, .073f, .011f, Ochre, 0, Quaternion.Euler(0, 0, 45));
            leaf.Panel(latch, 1.173f, -.059f, .204f, .258f, .034f, Bronze, .019f);
            for (int side = -1; side <= 1; side += 2)
            for (int row = -1; row <= 1; row += 2)
                leaf.Stud(latch + side * .08f, 1.173f + row * .101f, -.079f, .013f, Brass, 6);
            leaf.Stud(latch, 1.173f, -.099f, .062f, Iron, 18);
            leaf.Stud(latch, .886f, -.066f, .08f, Bronze, 20);
            leaf.Panel(latch, .828f, -.066f, .14f, .154f, .026f, Bronze, .017f);
            leaf.Stud(latch, .886f, -.079f, .032f, Dark, 20);
            leaf.Panel(latch, .837f, -.083f, .031f, .09f, .009f, Dark, .005f);
            for (int side = -1; side <= 1; side += 2)
                leaf.Stud(latch + side * .048f, .777f, -.08f, .008f, Brass, 6);
            leaf.Panel(latch, 1.173f, .078f, .091f, .153f, .094f, Bronze, .023f);
            leaf.Panel(latch + .133f, 1.173f, .145f, .334f, .053f, .042f, Brass, .021f);
            leaf.Bake(this, face);
            doorLever = Group("Lever", face, new(latch, 1.173f, -.131f));
            var lever = new Mould();
            lever.Panel(.209f, 0, 0, .526f, .094f, .053f, Brass, .044f);
            lever.Stud(0, 0, -.027f, .045f, Bronze, 18);
            lever.Stud(.409f, 0, -.027f, .032f, Bronze, 14);
            lever.Bake(this, doorLever);
        }

        // One shared pair of atlases keeps the enamel, aged fittings, the
        // rubber dots and the lit glass in the same draw per moving part.
        internal enum Coat
        {
            Dark, Iron, Rubber, Jade, Lacquer, Slate, Pipe, Bronze,
            Brass, Ochre, Alloy, Cream, Sand, Cord, Grip, Stone,
            StoneB, StoneC, Tile, TileB, TileC, Honey, Bulb, MutedLight, Linen
        }

        const int TilePixels = 96, Columns = 8, Rows = 4;

        void Glazes()
        {
            int[] paints =
            {
                0x130f10, 0x323639, 0x382f2b, 0x244742, 0x39605a, 0x354c5b, 0x275350, 0xb97b3f,
                0xefab4c, 0xdf9139, 0x816f58, 0xf1d2ac, 0xc1a484, 0x923926, 0x483d37, 0x8a7869,
                0x937969, 0x856f60, 0xe1c4ab, 0xd9bca3, 0xe7c9b3, 0xf59632, 0xffdd89, 0xad875b, 0xac9987
            };
            int width = Columns * TilePixels, height = Rows * TilePixels;
            var albedo = new Color32[width * height];
            var glow = new Color32[albedo.Length];
            var random = new System.Random(708);
            for (int k = 0; k < paints.Length; k++)
            {
                var coat = (Coat)k;
                Color dye = new Color32((byte)(paints[k] >> 16), (byte)(paints[k] >> 8), (byte)paints[k], 255);
                float power = coat switch
                {
                    Bulb => 1f, Honey => .491f, MutedLight => .35f, Dark => 0,
                    _ => .136f
                };
                for (int y = 0; y < TilePixels; y++)
                for (int x = 0; x < TilePixels; x++)
                {
                    float u = x / (TilePixels - 1f), v = y / (TilePixels - 1f);
                    float edge = Mathf.Min(Mathf.Min(u, v), Mathf.Min(1 - u, 1 - v));
                    float fleck = (float)random.NextDouble();
                    float grain = (fleck - .5f) * .053f;
                    float shade = Mathf.Min(.335f, edge * 4.2f) + .644f;
                    var surface = dye;
                    if (coat == Grip)
                    {
                        float tx = x % 24 - 12, ty = y % 24 - 12;
                        float d = tx * tx + ty * ty;
                        shade = d > 102 ? .73f : d > 79 ? .83f + tx * .033f : 1;
                    }
                    else if (coat == Honey)
                        shade = 1.1f - .331f * (u - .5f) * (u - .5f);
                    else if (coat is Jade or Lacquer or Pipe or Slate)
                    {
                        float p = Mathf.PerlinNoise(u * 8, v * 9 + k);
                        grain += .111f * (p - .5f);
                        float worn = Mathf.SmoothStep(0, 1, (.066f * p - edge) * 66);
                        surface = Color.Lerp(dye, new(.756f, .411f, .199f), worn * (.23f + .185f * fleck));
                    }
                    else if (coat is Stone or StoneB or StoneC)
                        grain += .165f * (Mathf.PerlinNoise(u * 3 + k, v * 3) - .5f);
                    int pixel = (k / Columns * TilePixels + y) * width + k % Columns * TilePixels + x;
                    Color tint = surface * (grain + shade);
                    albedo[pixel] = tint;
                    glow[pixel] = tint * power;
                }
            }
            Texture2D Make(Color32[] pixels, string label)
            {
                var map = new Texture2D(width, height, TextureFormat.RGB24, true) { name = label };
                map.SetPixels32(pixels);
                map.Apply(true, true);
                return map;
            }
            interiorEnamel = Paint(0xffffff, 2.28f);
            interiorEnamel.name = "Lift and corridor enamel";
            enamelTiles = Make(albedo, "Enamel colour");
            lampTiles = Make(glow, "Enamel practicals");
            interiorEnamel.SetTexture("_BaseMap", enamelTiles);
            interiorEnamel.SetTexture("_EmissionMap", lampTiles);
        }

        // Extrude a convex section, round the silhouette on stamped pieces and
        // merge the small hardware into the same mesh as its supporting panel.
        sealed class Mould
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> triangles = new();
            readonly Vector2[] section = new Vector2[64];

            public void Bake(FirstArrival arrival, Transform parent)
            {
                var mesh = new Mesh { name = parent.name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                arrival.interiorMeshes.Add(mesh);
                parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial = arrival.interiorEnamel;
            }

            public void Panel(float x, float y, float z, float w, float h, float depth,
                Coat coat, float round = 0, Quaternion rotation = default)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                int count = 0;
                for (int i = 0; i < 4; i++)
                {
                    int dx = i == 0 || i == 3 ? 1 : -1, dy = i < 2 ? 1 : -1;
                    Vector2 corner = new(dx * (w * .5f - round), dy * (h * .5f - round));
                    if (round == 0) section[count++] = corner;
                    else for (int j = 0; j <= 3; j++)
                    {
                        float angle = (i * 3 + j) * Mathf.PI / 6;
                        section[count++] = corner + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * round;
                    }
                }
                Extrude(new(x, y, z), rotation, count, w, h, depth, coat, 1);
            }

            public void Stud(float x, float y, float z, float radius, Coat coat, int sides = 8)
                => Tube(new(x, y, z - .009f), new(x, y, z + .009f), radius, coat, sides);

            public void Dial(float y, float z, float r, Coat coat)
            {
                for (int i = 0; i <= 32; i++)
                    section[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 32), Mathf.Sin(i * Mathf.PI / 32)) * r;
                Extrude(new(0, y, z), Quaternion.identity, 33, r * 2, r * 2, .019f, coat, 1);
            }

            public void Tube(Vector3 from, Vector3 to, float radius, Coat coat, int sides = 8, float endRadius = 0)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = 2 * Mathf.PI * i / sides;
                    section[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                }
                var axis = to - from;
                Extrude((from + to) * .5f, Quaternion.FromToRotation(Vector3.forward, axis), sides,
                    2 * radius, 2 * radius, axis.magnitude, coat, endRadius > 0 ? endRadius / radius : 1);
            }

            void Extrude(Vector3 point, Quaternion orientation, int count, float w, float h, float depth,
                Coat coat, float scale)
            {
                var dz = orientation * Vector3.forward * (depth * .5f);
                var start = point - dz;
                var end = point + dz;
                var tile = new Vector2((int)coat % Columns + .5f, (int)coat / Columns + .5f);
                void Add(Vector3 position, float u, float v)
                {
                    vertices.Add(position);
                    uv.Add(new((tile.x + .946f * u) / Columns, (tile.y + .946f * v) / Rows));
                }
                void Tri(int a, int b, int c)
                {
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                }
                int cap = vertices.Count;
                Add(start, 0, 0);
                Add(end, 0, 0);
                for (int i = 0; i < count; i++)
                {
                    var p = section[i];
                    Vector3 v = orientation * (Vector3)p;
                    Add(start + v, p.x / w, p.y / h);
                    Add(end + scale * v, p.x / w, p.y / h);
                }
                // Narrow end faces should sample within their tile even at
                // grazing angles, without picking up neighbouring lightmaps.
                float edge = coat is Grip or Stone or StoneB or StoneC ? .5f : .085f;
                for (int i = 0; i < count; i++)
                {
                    int a = cap + 2 + 2 * i;
                    int b = cap + 2 + 2 * ((i + 1) % count);
                    Tri(cap, b, a);
                    Tri(cap + 1, a + 1, b + 1);
                    int index = vertices.Count;
                    Add(vertices[a], -edge, -edge);
                    Add(vertices[b], edge, -edge);
                    Add(vertices[b + 1], edge, edge);
                    Add(vertices[a + 1], -edge, edge);
                    Tri(index, index + 1, index + 2);
                    Tri(index, index + 2, index + 3);
                }
            }
        }
    }
}
