#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Transform BuildIntakeCard(Transform parent)
        {
            var card = Child(parent, "Card", default);
            var trim = Housing(.054f);
            var paper = Paint("FAE6B9", 0, .12f, .12f);
            var polished = Paint("435451", .05f, .46f);

            // Origin at the lip, opposite each of the two fingers and the thumb.
            // Keep the worn lands flush with the contact planes at -54.5 and +44 mm.
            Piece(card, "Grip rail", new(0,-.0505f,-.00525f), new(.160f,.101f,.0905f), enamel, trim);
            Piece(card, "Thumb land", new(0,-.059f,.041f), new(.083f,.074f,.006f), rubber);
            for (int s=-1; s<=1; s+=2)
            {
                float x = s*.033f;
                Piece(card, "Finger land", new(x,-.059f,-.0515f), new(.056f,.074f,.006f), polished, trim);
                Piece(card, "Guide", new(x,-.014f,-.0505f), new(.041f,.006f,.001f), cream);
            }

            Piece(card, "Pressed case", new(0,-.192f,0), new(.322f,.188f,.050f), dark, trim);
            Piece(card, "Rolled rim", new(0,-.192f,-.023f), new(.319f,.184f,.011f), steel, trim);
            Piece(card, "Enamel frame", new(0,-.192f,-.027f), new(.313f,.178f,.008f), jade, trim);
            Piece(card, "Recess", new(0,-.192f,-.031f), new(.278f,.154f,.003f), rubber, trim);
            Piece(card, "Order slip", new(0,-.192f,-.0325f), new(.272f,.148f,.002f), paper, trim);
            for (int s=-1; s<=1; s+=2)
            {
                Piece(card, "Shoe", new(.113f*s,-.286f,0), new(.069f,.012f,.062f), rubber);
                Piece(card, "Paper clip", new(.137f*s,-.192f,-.0335f), new(.017f,.045f,.006f), brass);
                for (int j=-1; j<=1; j+=2)
                {
                    var at = new Vector3(.147f*s,-.192f+.069f*j,-.031f);
                    Disc(card,"Fastener",at,.012f,.003f/drum.bounds.size.y,brass);
                    Piece(card,"Slot",at+Vector3.back*.0015f,new(.009f,.002f,.001f),dark)
                        .localRotation = Quaternion.Euler(0,0,27*s+11*j);
                }
            }

            // The old intake badge carries the same silhouette as the receiver.
            var portrait = Child(card,"Badge",new(-.086f,-.211f,-.034f));
            Piece(portrait,"Ground",default,new(.078f,.084f,.001f),jade,trim);
            Piece(portrait,"Shell",new(0,-.032f,-.001f),new(.051f,.020f,.001f),cream);
            Piece(portrait,"Aerial",new(0,.027f,-.001f),new(.003f,.020f,.001f),cream);
            Disc(portrait,"Tip",new(0,.035f,-.002f),.008f,.001f/drum.bounds.size.y,cream);
            Piece(portrait,"Head",new(0,0,-.001f),new(.063f,.041f,.001f),cream);
            Piece(portrait,"Visor",new(0,0,-.002f),new(.054f,.033f,.001f),dark);
            for (int s=-1; s<=1; s+=2)
                Disc(portrait,"Eye",new(.012f*s,.002f,-.003f),.012f,.001f/drum.bounds.size.y,cream);
            PrintIntakeCard(card);
            return card;
        }

        void PrintIntakeCard(Transform card)
        {
            var print = new GameObject("Print", typeof(Canvas)).GetComponent<Canvas>();
            print.renderMode = RenderMode.WorldSpace;
            print.transform.SetParent(card, false);
            print.transform.localPosition = new(0,-.192f,-.034f);
            print.transform.localScale = Vector3.one*.0005f;
            ((RectTransform)print.transform).sizeDelta = new(544,296);
            var ink = new Color32(25,58,61,255);
            var red = new Color32(177,52,33,255);

            RectTransform Lettering(string title, int x, int y, int size, int width, Color32 colour)
            {
                var label = new GameObject(title,typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(print.transform,false);
                label.rectTransform.sizeDelta = new(width,size*1.5f);
                label.rectTransform.anchoredPosition = new(x,y);
                label.font = font;
                label.fontSize = size;
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.color = colour;
                label.text = title;
                return label.rectTransform;
            }

            Lettering("C-07",-172,87,55,166,ink);
            Lettering("ПРИЁМЩИК",92,94,43,315,ink);
            Lettering("БОРИС",92,15,86,320,ink);
            var stamp = Lettering("В РАБОТЕ",92,-81,54,315,red);
            stamp.localRotation = Quaternion.Euler(0,0,5);
            for (int s=-1; s<=1; s+=2)
            {
                void Border(float x, float y, float w, float h)
                {
                    var line = new GameObject("Ink",typeof(Image)).GetComponent<Image>();
                    line.transform.SetParent(stamp,false);
                    line.rectTransform.sizeDelta = new(w,h);
                    line.rectTransform.anchoredPosition = new(x,y);
                    line.raycastTarget = false;
                    line.color = red;
                }
                Border(0,s*39,309,5);
                Border(s*152,0,5,78);
            }
        }
    }
}
#endif
