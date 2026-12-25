using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed partial class EquipmentShop
    {
        // The old housing remains the interaction target. Its collider is shared with FirstArrival.
        public Transform ConsoleRoot { get; private set; }
        public bool ConsoleFocused => ConsoleRoot && IsOpen && Time.timeScale > 0 && Time.time >= focusReady;
        public bool DocumentBusy { get; set; }
        public event Action<OrderDefinition> PrintOrder;
        public void LeaveConsole() => Close();

        const int BackKey = 5, EnterKey = 6, Dial = 7;
        static readonly Page[] Sections = { Page.Reception, Page.Shop, Page.Inventory, Page.Accounts, Page.Mail };
        static readonly string[] Captions = { "Приёмная", "Магазин", "Склад", "Финансы", "Почта" };
        static readonly string[] Headings = { "Заказы на смену", "Товары мастерской", "Запасы и хранение",
            "Итоги смены", "Входящие письма" };
        readonly Transform[] controls = new Transform[8];
        readonly Vector3[] rests = new Vector3[8];
        readonly float[] presses = new float[7];
        readonly Material[] indicators = new Material[5];
        readonly Material[] caps = new Material[8];
        readonly Dictionary<Material, Color> reflected = new();
        readonly Dictionary<string, Material> consolePaint = new();
        Material glass;
        Texture2D phosphor;
        float dialAngle, focusReady, oldFov;
        Pose previousEye;
        bool powered, dialing, rotating, stepped;
        Vector2 pressPosition;
        int hover = -1, freezePreview = -1;
        const float ApproachTime = .38f;

        public void InstallConsole(Transform desktop)
        {
            if (ConsoleRoot || gameObject.scene.name != "CoastalWorkshop") return;
            var model = Resources.Load<GameObject>("C07Console/Console");
            if (!model) return;
            GetComponent<Renderer>().enabled = false;
            transform.localScale = Vector3.one;
            transform.SetPositionAndRotation(desktop.TransformPoint(0, .51f, 0), desktop.rotation);
            var housing = GetComponent<BoxCollider>();
            housing.enabled = true;
            housing.size = new Vector3(1.32f, 1.02f, .20f);
            housing.center = new Vector3(0, 0, -.10f);
            var oldScreen = session.Window.transform.Find("WindowDisplay");
            if (oldScreen) oldScreen.gameObject.SetActive(false);
            ConsoleRoot = Instantiate(model, transform, false).transform;
            ConsoleRoot.name = "Console";
            ConsoleRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var enamel = Resources.Load<Texture2D>("C07Console/Enamel");
            foreach (var part in ConsoleRoot.GetComponentsInChildren<MeshRenderer>())
            {
                int key = part.name switch
                {
                    "Key0" => 0, "Key1" => 1, "Key2" => 2, "Key3" => 3, "Key4" => 4,
                    "Back" => BackKey, "Enter" => EnterKey, "Dial" => Dial, _ => -1
                };
                if (key >= 0)
                {
                    controls[key] = part.transform;
                    rests[key] = part.transform.localPosition;
                }
                var slots = part.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i]) slots[i] = ConsoleMaterial(slots[i].name, key, enamel);
                part.sharedMaterials = slots;
            }
            BuildReadout();
            InstallPrinter();
            PowerConsole(ScreenPowered);
        }

        Material ConsoleMaterial(string id, int key, Texture enamel)
        {
            // FBX material names carry sRGB, metalness and polish from the model source.
            var data = id.Split('_');
            string kind = data.Length > 1 ? data[1] : "";
            string slot = kind is "Selection" or "Key" or "Crimson" ? id + key : id;
            if (consolePaint.TryGetValue(slot, out var existing)) return existing;
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = slot };
            consolePaint.Add(slot, paint);
            if (data.Length >= 5 && ColorUtility.TryParseHtmlString("#" + data[2], out var color))
            {
                paint.color = color;
                if (int.TryParse(data[3], out int metal)) paint.SetFloat("_Metallic", metal * .01f);
                if (int.TryParse(data[4], out int polish)) paint.SetFloat("_Smoothness", polish * .01f);
            }
            if (kind is "Frame" or "Enamel" or "Crimson" or "Sage" or "Key") paint.SetTexture("_BaseMap", enamel);
            // Warm bounce from the tube catches the front faces even with the ceiling lights off.
            if (kind is "Key" or "Crimson" or "Sage" or "Enamel" or "Frame")
            {
                if (kind == "Key") paint.color = new Color32(137, 123, 111, 255);
                if (kind == "Sage") paint.color = new Color32(98, 145, 108, 255);
                if (key >= 0 && kind is "Key" or "Crimson") caps[key] = paint;
                float bounce = kind switch { "Key" => .18f, "Crimson" or "Sage" => .22f, _ => .075f };
                reflected.Add(paint, paint.color.linear * bounce);
                paint.EnableKeyword("_EMISSION");
                paint.SetTexture("_EmissionMap", enamel);
            }
            if (kind is "Selection" or "Pointer" or "Amber" or "Glass" or "Filament")
            {
                paint.EnableKeyword("_EMISSION");
                if (kind == "Selection" && key >= 0 && key < 5) indicators[key] = paint;
                if (kind == "Glass")
                {
                    glass = paint;
                    phosphor = PhosphorTexture();
                    paint.SetTexture("_EmissionMap", phosphor);
                }
            }
            return paint;
        }

        static Texture2D PhosphorTexture()
        {
            const int w = 512, h = 210;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.Abs((x + .5f) * 2 / w - 1), v = Mathf.Abs((y + .5f) * 2 / h - 1);
                float border = Mathf.Pow(u, 12) + Mathf.Pow(v, 10);
                float light = .16f + .06f * (1 - u * v) + border * .23f;
                if ((y & 1) == 0) light *= .84f;
                pixels[y * w + x] = new Color(light, light * .46f, light * .12f);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        void PowerConsole(bool on)
        {
            powered = on;
            foreach (var paint in consolePaint.Values)
            {
                if (!paint.IsKeywordEnabled("_EMISSION")) continue;
                if (reflected.TryGetValue(paint, out var bounce))
                {
                    paint.SetColor("_EmissionColor", on ? bounce : Color.black);
                    continue;
                }
                bool lens = paint == glass, rim = paint.name.StartsWith("C07_Filament_");
                if (!lens) paint.color = on ? new Color(.85f, .45f, .09f) : new Color(.18f, .13f, .09f);
                paint.SetColor("_EmissionColor", !on ? Color.black : lens ? Color.white
                    : rim ? new Color(.35f, .08f, .01f) : new Color(1.25f, .41f, .035f));
            }
            readout.gameObject.SetActive(on);
            if (on) DrawConsole();
            else
            {
                if (IsOpen) Close();
                projection.Hide();
            }
        }

        void DisposeConsole()
        {
            if (session && session.Window) session.Window.Paid -= OrderPaid;
            foreach (var material in consolePaint.Values) Destroy(material);
            if (phosphor) Destroy(phosphor);
        }

        void ApproachConsole()
        {
            var view = visitor.View;
            previousEye = new Pose(view.transform.localPosition, view.transform.localRotation);
            oldFov = view.fieldOfView;
            focusReady = Time.time + ApproachTime;
            freezePreview = -1;
            feedback = "";
            DrawConsole();
            WorkshopAudio.Play(WorkshopSound.UiClick, .12f, ConsoleRoot.position);
        }

        void RetreatFromConsole()
        {
            InterruptConsoleGesture();
            DocumentBusy = false;
            var player = visitor.GetComponent<PlayerController>();
            if (player && player.View)
                player.ReturnView(previousEye.position, previousEye.rotation, visitor.isActiveAndEnabled && isActiveAndEnabled, oldFov);
            if (consolePicture.enabled) projection.Freeze();
        }

        void FrameConsole()
        {
            var view = visitor.View;
            var mount = view.transform.parent;
            var eye = ConsoleRoot.TransformPoint(0, .36f, -1.78f);
            var aim = ConsoleRoot.rotation * Quaternion.Euler(12, 0, 0);
            float field = 2 * Mathf.Atan(Mathf.Max(.335f, .51f / view.aspect)) * Mathf.Rad2Deg;
            float t = Mathf.SmoothStep(0, 1, 1 - (focusReady - Time.time) / ApproachTime);
            view.transform.SetPositionAndRotation(Vector3.Lerp(mount.TransformPoint(previousEye.position), eye, t),
                Quaternion.Slerp(mount.rotation * previousEye.rotation, aim, t));
            view.fieldOfView = Mathf.Lerp(oldFov, field, t);
        }

        // Closing reception leaves the independent transport line live for supper.
        bool ScreenPowered => session.Window.TerminalReady &&
            (session.Ending is ShiftEnding.None or ShiftEnding.Close || IsOpen);

        void UpdateConsole()
        {
            if (powered != ScreenPowered) PowerConsole(ScreenPowered);
            if (!powered || Time.timeScale == 0) return;
            // Restoring an open record needs one render before we can leave a still on the glass.
            if (!IsOpen && freezePreview >= 0 && Time.frameCount >= freezePreview)
            {
                projection.Freeze();
                freezePreview = -1;
            }
            UpdatePaper();
            if (shownPhase != session.Window.Phase || callAvailable != session.Window.CanCallVisitor ||
                shownOrder != Current || completed != session.CompletedOrders || shownBalance != session.Balance ||
                shownParcel != session.ParcelPending || shownTest != session.IsRepairComplete)
                DrawConsole();
            if (IsOpen)
            {
                FrameConsole();
                if (ConsoleFocused && !DocumentBusy && !HandlePaper()) ReadControls();
            }
            for (int i = 0; i < Dial; i++)
            {
                if (!controls[i]) continue;
                float depth = Mathf.Clamp01(presses[i] / .075f);
                controls[i].localPosition = rests[i] + Vector3.forward * (.009f * depth + (hover == i ? .0015f : 0));
                presses[i] = Mathf.Max(0, presses[i] - Time.deltaTime);
            }
            if (controls[Dial]) controls[Dial].localRotation = Quaternion.RotateTowards(controls[Dial].localRotation,
                Quaternion.Euler(0, 0, dialAngle), 620 * Time.deltaTime);
        }

        int PointedControl(Vector2 pixel)
        {
            var ray = visitor.View.ScreenPointToRay(pixel);
            for (int i = controls.Length - 1; i >= 0; i--)
            {
                var key = controls[i];
                if (!key) continue;
                var plane = new Plane(ConsoleRoot.forward, key.position - ConsoleRoot.forward * (i == Dial ? .061f : .018f));
                if (!plane.Raycast(ray, out float distance)) continue;
                Vector3 offset = ConsoleRoot.InverseTransformVector(ray.GetPoint(distance) - key.position);
                if (i == Dial ? offset.x * offset.x + offset.y * offset.y <= .072f * .072f
                    : Mathf.Abs(offset.x) <= (i < BackKey ? .09f : .059f) && Mathf.Abs(offset.y) <= .051f)
                    return i;
            }
            return -1;
        }

        internal void InterruptConsoleGesture()
        {
            rotating = dialing = stepped = false;
            HoverControl(-1);
            bool redraw = stamp || tearing;
            ReleasePaper();
            if (redraw && powered) DrawConsole();
        }

        void HoverControl(int index)
        {
            if (index == hover) return;
            hover = index;
            for (int i = 0; i < caps.Length; i++)
            {
                var cap = caps[i];
                if (!cap) continue;
                cap.SetColor("_EmissionColor", powered ? reflected[cap] * (i == hover ? 2.2f : 1f) : Color.black);
            }
            UpdateKeyHints();
        }

        void ReadControls()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys?.escapeKey.wasPressedThisFrame == true) return;
            Vector2 pixel = mouse?.position.ReadValue() ?? default;
            int pointed = mouse != null ? PointedControl(pixel) : -1;
            HoverControl(pointed);
            if (keys?.backspaceKey.wasPressedThisFrame == true || keys?.leftArrowKey.wasPressedThisFrame == true ||
                mouse?.rightButton.wasPressedThisFrame == true)
            {
                if (rotating || dialing) InterruptConsoleGesture();
                else PressControl(BackKey);
                return;
            }
            if (rotating || dialing)
            {
                if (mouse == null || !mouse.leftButton.isPressed)
                {
                    if (dialing && !stepped && pointed == Dial) TurnConsole(1);
                    InterruptConsoleGesture();
                    return;
                }
                var delta = pixel - pressPosition;
                if (rotating)
                {
                    projection.Turn(delta.x / visitor.View.pixelHeight * 6);
                    pressPosition = pixel;
                }
                else if (Mathf.Abs(delta.x + delta.y) > visitor.View.pixelHeight * .023f)
                {
                    TurnConsole(delta.x + delta.y > 0 ? 1 : -1);
                    pressPosition = pixel;
                    stepped = true;
                }
                return;
            }
            if (mouse?.leftButton.wasPressedThisFrame == true)
            {
                pressPosition = pixel;
                if (pointed == Dial) dialing = true;
                else if (pointed >= 0) PressControl(pointed);
                else if (consolePicture.enabled && RectTransformUtility.RectangleContainsScreenPoint(
                    consolePicture.rectTransform, pixel, visitor.View)) rotating = true;
                return;
            }
            if (keys != null)
            {
                for (int i = 0; i < 5; i++)
                    if (keys[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame) { PressControl(i); return; }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                { PressControl(EnterKey); return; }
            }
            float scroll = mouse?.scroll.ReadValue().y ?? 0;
            if (keys?.downArrowKey.wasPressedThisFrame == true || scroll < 0) TurnConsole(1);
            else if (keys?.upArrowKey.wasPressedThisFrame == true || scroll > 0) TurnConsole(-1);
        }

        void PressControl(int key)
        {
            presses[key] = .14f;
            WorkshopAudio.Play(key == EnterKey ? WorkshopSound.LeverPress : WorkshopSound.UiClick,
                .22f, controls[key].position);
            feedback = "";
            if (key == EnterKey) ConfirmConsole();
            else
            {
                if (key < BackKey) page = Sections[key];
                expanded = deferred = false;
                DrawConsole();
            }
        }

        void TurnConsole(int amount)
        {
            if (expanded && !PaymentChoice || !expanded && rows.Count <= 1) return;
            dialAngle -= amount * 36;
            WorkshopAudio.Play(WorkshopSound.UiClick, .14f, controls[Dial].position);
            feedback = "";
            if (expanded) deferred = !deferred;
            else selected[(int)page] = (Selected + amount + rows.Count) % rows.Count;
            DrawConsole();
        }
    }
}
