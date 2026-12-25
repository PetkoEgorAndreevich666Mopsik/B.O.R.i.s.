using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The belt has an independent dispatch button. The loose plug feeds the terminal only.
    internal sealed class TerminalSupply
    {
        public const float Travel = .048f;
        static readonly Color Amber = new(1f, .34f, .06f);
        static readonly Color Green = new(.16f, .94f, .62f);
        readonly Transform plug;
        readonly Renderer led;
        readonly Material lamp;
        readonly MaterialPropertyBlock paint = new();
        readonly Text state, order, notice;
        float depth = -1f;

        public bool Connected => depth >= 1f;
        public Color Signal => Connected ? Green : Amber;
        public Vector3 Contact => plug.TransformPoint(0, 0, .5f);

        public TerminalSupply(Transform window, Text state, Text order, Renderer indicator)
        {
            this.state = state;
            this.order = order;
            notice = Object.Instantiate(order, order.transform.parent, false);
            notice.name = "Terminal fault";
            notice.rectTransform.anchoredPosition = Vector2.zero;
            notice.resizeTextForBestFit = false;
            notice.supportRichText = true;
            notice.fontSize = 26;
            notice.alignment = TextAnchor.MiddleCenter;
            notice.raycastTarget = false;

            var root = new GameObject("Terminal supply").transform;
            root.SetParent(window, false);
            var enamel = window.Find("ConveyorCabinet").GetComponent<Renderer>().sharedMaterial;
            var dark = new Color(.047f, .078f, .079f);
            var steel = new Color(.24f, .32f, .33f);
            var brass = new Color(.91f, .48f, .11f);

            Renderer Box(string name, Vector3 position, Vector3 size, Color color, Material material = null)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name = name;
                obj.transform.SetParent(root, false);
                obj.transform.localPosition = position;
                obj.transform.localScale = size;
                var collider = obj.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                var surface = obj.GetComponent<Renderer>();
                surface.sharedMaterial = material != null ? material : enamel;
                paint.SetColor("_BaseColor", color);
                surface.SetPropertyBlock(paint);
                return surface;
            }

            // Run the conduit below the rollers and around the side of the cabinet.
            Box("Conduit", new(.17f, .635f, 1.561f), new(1.73f, .032f, .032f), dark);
            Box("Conduit", new(-.68f, .68f, 1.561f), new(.032f, .09f, .032f), dark);
            Box("Conduit", new(1.02f, .635f, .89f), new(.032f, .032f, 1.34f), dark);
            Box("Conduit", new(1.02f, .86f, .236f), new(.032f, .46f, .032f), dark);
            for (int i = 0; i < 3; i++)
                Box("Cable clip", new(-.35f + .54f * i, .635f, 1.56f), new(.033f, .057f, .063f), steel);
            Box("Recess", new(-.66f, .797f, 1.535f), new(.395f, .195f, .095f), steel);
            Box("Socket", new(-.69f, .795f, 1.585f), new(.228f, .16f, .023f), dark);
            foreach (float x in new[] { -.745f, -.635f })
                Box("Contact", new(x, .795f, 1.606f), new(.028f, .048f, .028f), brass);
            plug = Box("Supply plug", new(-.69f, .795f, 1.644f), new(.185f, .124f, .056f), brass).transform;
            lamp = new Material(indicator.sharedMaterial);
            lamp.EnableKeyword("_EMISSION");
            indicator.sharedMaterial = lamp;
            led = Box("Power lamp", new(-.51f, .795f, 1.587f), new(.036f, .09f, .014f), Amber, lamp);
            // The monitor is out of frame during the close-up of Boris's hand.
            var plaque = new GameObject("Supply label", typeof(Canvas)).GetComponent<Canvas>();
            plaque.renderMode = RenderMode.WorldSpace;
            plaque.transform.SetParent(root, false);
            plaque.transform.SetLocalPositionAndRotation(new(-.218f, .79f, 1.542f), Quaternion.Euler(0, 180, 0));
            plaque.transform.localScale = Vector3.one * .001f;
            var stencil = Object.Instantiate(state, plaque.transform, false);
            stencil.name = "Terminal supply stencil";
            stencil.rectTransform.anchoredPosition = Vector2.zero;
            stencil.rectTransform.sizeDelta = new Vector2(416, 126);
            stencil.fontSize = 39;
            stencil.color = new Color(.85f, .81f, .66f);
            stencil.text = "ПИТАНИЕ\nТЕРМИНАЛА";
            SetContact(0f);
        }

        public void Dispose() => Object.Destroy(lamp);

        public void SetContact(float value)
        {
            if (depth == value) return;
            depth = value;
            plug.localPosition = new Vector3(-.69f, .795f, 1.644f - Travel * value);
            paint.SetColor("_BaseColor", Signal);
            paint.SetColor("_EmissionColor", Signal * 2f);
            led.SetPropertyBlock(paint);
            notice.text = Connected
                ? "<color=#72EBC7><b><size=41>ПИТАНИЕ\nВ НОРМЕ</size></b></color>\n\nЗапуск терминала…"
                : "<color=#FFAB51><b><size=41>ТЕРМИНАЛ\nНЕИСПРАВЕН</size></b></color>\n\nРаботает только\nкнопка выдачи";
        }

        public void Display(bool ready, bool walking)
        {
            // If the reception save fails Boris returns to the bench, and the plug
            // must also return to its previous position before another attempt.
            if (!walking && depth != (ready ? 1f : 0f)) SetContact(ready ? 1f : 0f);
            state.enabled = order.enabled = ready;
            notice.enabled = !ready;
        }
    }
}
