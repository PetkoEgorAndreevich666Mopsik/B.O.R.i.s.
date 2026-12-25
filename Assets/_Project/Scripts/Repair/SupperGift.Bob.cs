using UnityEngine;
using static BORis.MiraMesh.Finish;

namespace BORis
{
    public partial class BobServiceRig
    {
        internal void PrepareSupper(Vector3 start, Quaternion rotation)
        {
            Apply(start, rotation, false, false, 0, 2, false, 0, 0, 0);
            var cup = Node("Cup");
            cup.gameObject.SetActive(true);
            cup.SetPositionAndRotation(CupSeat.position, CupSeat.rotation * Quaternion.Euler(0, 75, 0));
            Node("Meal").SetPositionAndRotation(MealSeat.position, MealSeat.rotation);
            DressTray();
        }

        internal void OfferSupper(float lift)
        {
            // The lowered neck clears the shutter. Straighten up before the little bow.
            nodes["Neck"].localPosition = rest["Neck"] - Vector3.up * (.123f * (1 - Step(lift, 0, .65f)));
            Serve(lift, 2, false);
            if (tea) tea.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(3 * Mathf.PI * lift) * Mathf.Sin(Mathf.PI * lift));
        }

        internal void WithdrawHand(float progress)
        {
            // Reuse the same two-link arm solution while the tray now belongs to the player.
            var tray = Node("Tray");
            var held = new Pose(tray.position, tray.rotation);
            Serve(1 - progress, 2, false, 1 - progress);
            tray.SetPositionAndRotation(held.position, held.rotation);
            nodes["Neck"].localPosition = rest["Neck"] - Vector3.up * (.123f * progress);
        }

        void DressTray()
        {
            var tray = Node("Tray");
            var paints = new Material[(int)Brass + 1];
            paints[(int)Brass] = surfaces["Bob_Brass"];
            paints[(int)Rubber] = surfaces["Bob_Rubber"];
            paints[(int)Case] = Surface("Gift · paper", new Color32(255, 242, 206, 255));
            paints[(int)Ink] = Surface("Gift · harbour", new Color32(27, 90, 109, 255));
            paints[(int)Mask] = Surface("Gift · sail", new Color32(255, 205, 49, 255));
            paints[(int)Copper] = Surface("Gift · flag", new Color32(255, 98, 68, 255));
            paints[(int)Felt] = Surface("Gift · foam", new Color32(112, 213, 198, 255));

            // A foot ring keeps the 43.5 mm palm socket clear of the mat.
            var foot = new MiraMesh();
            foot.Turn(Brass, 0, 0, 56, (139,-43), (144,-41), (147,-35), (147,-8), (152,-4),
                (155,2), (145,2), (140,-5), (140,-32), (135,-39), (139,-43));
            foot.Turn(Rubber, 0, 0, 56, (135,-46), (144,-46), (144,-41), (135,-41), (135,-46));
            supportMeshes.Add(foot.Build(tray, "Подставка подноса", paints));

            // Folded card, printed towards -Z. The sail and colours echo Mira's sticker.
            var card = new MiraMesh();
            card.Box(Case, 0, 0, 120, 1.6f, 0, 94);
            card.Quad(Case, new(-60,94,0), new(-60,6.5f,28), new(60,6.5f,28), new(60,94,0));
            void Mark(MiraMesh.Finish colour, float x, float y, float w, float h, float z = -1.1f) =>
                card.Quad(colour, new(x,y,z), new(x,y+h,z), new(x+w,y+h,z), new(x+w,y,z));
            Mark(Ink, -56, 4, 112, 3);
            Mark(Copper, -56, 85, 112, 3);
            Mark(Ink, -52, 24, 46, 46);
            Mark(Case, -30, 40, 1.6f, 24, -1.4f);
            Mark(Copper, -28, 60, 7, 4, -1.4f);
            card.Quad(Case, new(-46,42,-1.4f), new(-32,58,-1.4f), new(-32,58,-1.4f), new(-32,42,-1.4f));
            card.Quad(Mask, new(-26,42,-1.4f), new(-26,60,-1.4f), new(-26,60,-1.4f), new(-11,42,-1.4f));
            card.Quad(Mask, new(-40,33,-1.4f), new(-47,40,-1.4f), new(-11,40,-1.4f), new(-18,33,-1.4f));
            Mark(Felt, -46, 29, 34, 2, -1.4f);
            Mark(Ink, 3, 61, 46, 3);
            Mark(Ink, 3, 53, 37, 2);
            Mark(Ink, 3, 46, 43, 2);
            Mark(Copper, 19, 32, 30, 3);
            supportMeshes.Add(card.Build(tray, "Записка с причала", paints));
            tray.GetChild(tray.childCount - 1).SetLocalPositionAndRotation(
                new Vector3(.116f, .0115f, -.104f), Quaternion.Euler(13, -20, 0));
        }
    }
}
