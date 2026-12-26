using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        Renderer supplyLamp, sendLamp, receiveLamp;
        float signalStart;
        bool signalReturns;
        float displayedSolder = -1f;

        void PulseSignal(bool responds)
        {
            signalStart = Time.time;
            signalReturns = responds;
        }

        void UpdateSignalPath()
        {
            if (cover == null || cover.IsInstalled || solderJoint == null || connector == null
                || solderJoint.SegmentCount < 4 || awakeLens == null) return;
            if (supplyLamp == null) BuildSignalPath();

            // The missing copper exposes the dark substrate. Restore each piece as the
            // actual stroke reaches it, including strokes that start inside the break.
            if (displayedSolder != solderJoint.Progress)
            {
                displayedSolder = solderJoint.Progress;
                int middle = solderJoint.SegmentCount / 2;
                for (int i = middle - 2; i < middle + 2; ++i)
                    solderJoint.Segment(i).enabled = solderJoint.IsSegmentRepaired(i);
            }

            // This bar measures the local drive, downstream of the branch and plug.
            var power = Power;
            float t = IsProbing ? Time.time - signalStart : float.PositiveInfinity;
            supplyLamp.enabled = power.DrivePowered;
            sendLamp.enabled = power.DrivePowered && t < .65f;
            receiveLamp.enabled = power.DrivePowered && signalReturns && t >= .32f && t < .98f;
        }

        void BuildSignalPath()
        {
            // Reuse the printed trace's unit cube mesh. Only the original joint and
            // connector colliders participate in picking and soldering.
            var trace = solderJoint.Segment(0);
            var cube = trace.GetComponent<MeshFilter>().sharedMesh;
            var board = solderJoint.transform;
            var tint = new MaterialPropertyBlock();
            var graphite = new Color(.047f, .068f, .067f);
            var copper = new Color(.83f, .49f, .20f);

            Renderer Part(Transform parent, string label, Vector3 at, Vector3 size, Color color, bool lamp = false)
            {
                var piece = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(parent, false);
                piece.transform.localPosition = at;
                piece.transform.localScale = size;
                piece.GetComponent<MeshFilter>().sharedMesh = cube;
                var surface = piece.GetComponent<MeshRenderer>();
                surface.sharedMaterial = lamp ? awakeLens : trace.sharedMaterial;
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tint.SetColor("_BaseColor", color);
                tint.SetColor("_EmissionColor", lamp ? color * 1.8f : Color.black);
                tint.SetFloat("_Metallic", 0f);
                tint.SetFloat("_Smoothness", .28f);
                surface.SetPropertyBlock(tint);
                return surface;
            }

            Part(board, "Insulator", new(0, 0, .002f), new(.315f, .048f, .008f), graphite);
            // Torn edges lie inside the final bead. As solder fills the break its
            // thicker cross-section covers the foil from either direction.
            if (!solderJoint.IsRepaired)
            {
                var foil = new Color(.82f, .29f, .09f);
                Part(board, "Copper lip", new(-.024f, .003f, -.007f), new(.022f, .009f, .004f), foil)
                    .transform.localRotation = Quaternion.Euler(0, 0, 21);
                Part(board, "Copper lip", new(.024f, -.004f, -.007f), new(.016f, .009f, .004f), foil)
                    .transform.localRotation = Quaternion.Euler(0, 0, 28);
            }
            Part(board, "Driver IC", new(-.208f, 0, .006f), new(.05f, .066f, .022f), graphite);
            for (int pin = -1; pin <= 1; ++pin)
                Part(board, "Lead", new(-.188f, pin * .021f, -.002f), new(.03f, .009f, .007f), copper);

            // The lamps sit on the two end pads. Their shape and position distinguish
            // them from the steady power bar below the socket, even in greyscale.
            Renderer Pad(float x, string label)
            {
                Part(board, "Bezel", new(x, 0, -.008f), new(.04f, .047f, .009f), graphite);
                return Part(board, label, new(x, 0, -.015f), new(.028f, .032f, .005f),
                    new(1f, .41f, .075f), true);
            }
            sendLamp = Pad(-.171f, "Signal out");
            receiveLamp = Pad(.171f, "Signal in");
            Part(connector.transform, "Supply monitor", new(0, -.068f, -.024f), new(.103f, .043f, .052f), graphite);
            supplyLamp = Part(connector.transform, "Drive power", new(0, -.068f, -.052f),
                new(.079f, .019f, .005f), new(.20f, .94f, .78f), true);

            // The introduction moves the board forwards relative to SolderingRobot.
            // Re-seat the existing harness on its terminal in the rotated robot frame.
            var cable = board.parent.Find("PowerHarness");
            if (cable != null && cable.TryGetComponent<LineRenderer>(out var lead) && lead.positionCount == 3)
            {
                Vector3 start = cable.InverseTransformPoint(board.TransformPoint(.18f, 0, .002f));
                Vector3 end = cable.InverseTransformPoint(connector.transform.TransformPoint(.03f, -.08f, -.024f));
                lead.SetPosition(0, start);
                lead.SetPosition(1, new Vector3(end.x, start.y, end.z));
                lead.SetPosition(2, end);
            }
        }
    }
}
