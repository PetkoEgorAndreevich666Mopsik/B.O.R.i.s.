using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public enum WorkbenchPointerMode { Hidden, Dot, Hand, Turn, Flip }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WorkbenchPointer : MaskableGraphic
    {
        [SerializeField] Image hand;
        InteractionController interaction;
        RectTransform canvas;
        public WorkbenchPointerMode Mode { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        void LateUpdate()
        {
            if (interaction == null) interaction = GetComponentInParent<InteractionController>();
            var previous = Mode;
            Mode = WorkbenchPointerMode.Hidden;
            if (Time.timeScale != 0 && interaction && interaction.ZhuzhaStation is { } cleaner && cleaner && !cleaner.Reading)
            {
                Mode = cleaner.PointerMode;
                Cursor.visible = false;
            }
            else if (Time.timeScale != 0 && interaction && interaction.BobStation is { } bob && bob && !bob.Reading)
            {
                Mode = bob.PointerMode;
                Cursor.visible = false;
            }
            else if (Time.timeScale != 0 && interaction != null && interaction.IsAtWorkbench && !interaction.AtSpecialBench && interaction.Session?.Arrival?.BlocksInput != true)
            {
                bool overUI = interaction.IsPointerOverUI;
                bool tool = interaction.BrushSelected || interaction.SolderingSelected
                    || interaction.Robot != null && interaction.Robot.Leaving
                    || interaction.Welder != null && interaction.Welder.IsActive
                    || interaction.Screwdriver != null && interaction.Screwdriver.IsTurning;
                if (overUI || !tool && !interaction.IsViewMoving)
                    Mode = interaction.IsPlacingPart || !overUI && CanAct()
                        ? WorkbenchPointerMode.Hand : WorkbenchPointerMode.Dot;
                Cursor.visible = false;
            }
            if (Mode != previous) SetVerticesDirty();
            canvasRenderer.SetAlpha(Mode is WorkbenchPointerMode.Hand or WorkbenchPointerMode.Hidden ? 0f : 1f);
            if (hand != null) hand.enabled = Mode == WorkbenchPointerMode.Hand;
            if (Mode == WorkbenchPointerMode.Hidden) return;
            if (canvas == null) canvas = GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,
                Mouse.current?.position.ReadValue() ?? Vector2.zero, null, out Vector2 point);
            rectTransform.anchoredPosition = point;
            if (hand != null) hand.rectTransform.anchoredPosition = point;
            transform.SetAsLastSibling();
            if (hand != null) hand.transform.SetAsLastSibling();
        }

        bool CanAct()
        {
            var robot = interaction.Robot;
            if (robot == null || robot.IsTesting) return false;
            if (interaction.HeldPart != null || interaction.HeldLimb != null || interaction.PointedBoris) return true;
            if (interaction.PointedMount != null)
                return robot.CanAttachLimb && !interaction.PointedMount.Welded;
            if (interaction.PointedStand != null && interaction.PointedStand.Part != null)
                return !interaction.PointedStand.IsTesting;
            if (interaction.PointedScrew != null)
                return interaction.PointedScrew.IsRemoved ? robot.CanInsertScrew(interaction.PointedScrew, out _)
                    : robot.CanTurn(interaction.PointedScrew, out _);
            if (interaction.PointedConnector != null) return robot.CanToggleConnection(interaction.PointedConnector, out _);
            if (interaction.PointedJoint != null)
                return robot.IsIntroduction && !robot.Cover.IsInstalled
                    || interaction.SolderingAvailable && robot.CanSolder(interaction.PointedJoint, interaction.Session, out _);
            if (interaction.PointedLamp != null) return true;
            if (robot.IsMira && interaction.PointedDirt == robot.ShoulderDirt)
                return robot.StickerLifted || robot.CanRunTest(out _);
            if (interaction.PointedTestButton) return robot.CanRunTest(out _);
            return interaction.PointedPart != null && (robot.CanMove(interaction.PointedPart, out _)
                || interaction.PointedPart == robot.Cover && robot.LastCoverScrew() != null);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Mode is WorkbenchPointerMode.Turn or WorkbenchPointerMode.Flip)
            {
                DrawArrow(mesh, 5f, new Color(.09f, .12f, .12f, .95f));
                DrawArrow(mesh, 2.6f, color);
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f, b = (i + 1) * Mathf.PI * 2f / 24f;
                int start = mesh.currentVertCount;
                mesh.AddVert(Vector3.zero, color, Vector2.zero);
                mesh.AddVert(new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 2.5f, color, Vector2.zero);
                mesh.AddVert(new Vector3(Mathf.Cos(b), Mathf.Sin(b)) * 2.5f, color, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
            }
        }

        // Keep the aiming dot clear. The arc circles the picked axis, while
        // the two horizontal arrowheads show either direction of a roll.
        void DrawArrow(VertexHelper mesh, float width, Color ink)
        {
            void Line(Vector2 a, Vector2 b)
            {
                var side = Vector2.Perpendicular((b-a).normalized) * (width * .5f);
                int i = mesh.currentVertCount;
                mesh.AddVert(a-side, ink, Vector2.zero);
                mesh.AddVert(a+side, ink, Vector2.zero);
                mesh.AddVert(b+side, ink, Vector2.zero);
                mesh.AddVert(b-side, ink, Vector2.zero);
                mesh.AddTriangle(i, i+1, i+2);
                mesh.AddTriangle(i, i+2, i+3);
            }
            if (Mode == WorkbenchPointerMode.Flip)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var tip = new Vector2(17 * sign, 0);
                    Line(new Vector2(6 * sign, 0), tip);
                    Line(new Vector2(11 * sign, 6), tip);
                    Line(new Vector2(11 * sign, -6), tip);
                }
                return;
            }
            Vector2 Arc(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12;
            for (int i = 0; i < 24; i++) Line(Arc(i * .2f), Arc((i + 1) * .2f));
            Line(new Vector2(6, 5), Arc(0));
            Line(new Vector2(18, 5), Arc(0));
        }
    }
}
