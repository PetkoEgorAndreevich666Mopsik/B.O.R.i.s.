using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // Tab already belongs to the tablet. The two writable surfaces accept
        // a local hold gesture without taking focus or replacing the room action.
        InkSurface panelSurface, boardSurface, inkStroke;
        Text inkCaption;
        GameObject inkHint;
        Vector2Int inkLast;
        int inkColor = 1;
        float inkSaveAt, inkSearchAt;
        byte inkLastColor;
        bool inkPending;

        void InitInk()
        {
            if (postPlate)
                panelSurface = new InkSurface(postPlate,new(0,0,-.188f),new(.684f,.600f),true,state.panelInk);
            FindInkBoard();
            var strip = Block(arrivalScale.transform,"Подсказка маркера",0,0,622,34,new(.055f,.077f,.08f,.89f));
            strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = new(.5f,.86f);
            strip.rectTransform.anchoredPosition = Vector2.zero;
            strip.raycastTarget = false;
            inkCaption = Label(strip.transform,"",0,0,17,Paper,612,32);
            inkHint = strip.gameObject;
            inkHint.SetActive(false);
        }

        void FindInkBoard()
        {
            inkSearchAt = Time.unscaledTime + 1;
            var room = FindAnyObjectByType<C07Workshop>();
            if (!room) return;
            var surface = room.transform.Find("Приборы • 15А/Доска • рама на роликах");
            if (surface)
                boardSurface = new InkSurface(surface,new(.071f,1.558f,-.329f),new(.683f,.502f),false,state.boardInk);
        }

        internal void CaptureInk()
        {
            // Called on snapshot as well, so saving in the middle of a gesture is safe.
            if (panelSurface != null && panelSurface.dirty) state.panelInk = panelSurface.Store();
            if (boardSurface != null && boardSurface.dirty) state.boardInk = boardSurface.Store();
        }

        void DisposeInk()
        {
            panelSurface?.Dispose();
            boardSurface?.Dispose();
            panelSurface = boardSurface = inkStroke = null;
            if (inkHint) Destroy(inkHint);
        }

        void TickInk()
        {
            if (!inkHint) return;
            if (boardSurface == null && Time.unscaledTime >= inkSearchAt) FindInkBoard();
            InkSurface surface = null;
            Vector2Int pixel = default;
            var keys = Keyboard.current;
            if (Time.timeScale > 0 && keys != null && player && interaction && interaction.ShowReticle &&
                !BlocksInput && !Riding && !CarryingPhoto && session.IsProgressReady &&
                session.Transport?.IsCarrying != true && session.Window?.IsCarryingParcel != true &&
                !session.IsBorisWalking && session.Epilogue?.Carrying != true && session.Epilogue?.InDialogue != true)
            {
                var view = player.View.transform;
                var ray = new Ray(view.position,view.forward);
                int mask = ~(1 << player.gameObject.layer);
                if (panelSurface != null && postCoverT == 1 && postPlateT == 0 &&
                    panelSurface.Target(ray,mask,postPlateHit,out pixel))
                    surface = panelSurface;
                else if (boardSurface != null && boardSurface.Target(ray,mask,null,out pixel))
                    surface = boardSurface;
            }

            bool show = surface != null && RepairHUD.ShowControlHints;
            if (inkHint.activeSelf != show) inkHint.SetActive(show);
            if (surface != null)
            {
                bool board = surface == boardSurface;
                if (board && keys.vKey.wasPressedThisFrame) inkColor = inkColor % 3 + 1;
                if (show)
                    inkCaption.text = board ? InkSurface.Captions[inkColor-1] :
                        "M · вести маркером по панели      Shift + M · стереть пальцем";
                if (keys.mKey.isPressed)
                {
                    byte color = (byte)(keys.shiftKey.isPressed ? 0 : board ? inkColor : 1);
                    var start = inkStroke == surface && inkLastColor == color ? inkLast : pixel;
                    if (surface.Draw(start,pixel,color))
                    {
                        inkPending = true;
                        inkSaveAt = Time.unscaledTime + .55f;
                    }
                    inkStroke = surface;
                    inkLastColor = color;
                    inkLast = pixel;
                    return;
                }
            }
            inkStroke = null;
            if (inkPending && Time.unscaledTime >= inkSaveAt && session && session.IsProgressReady && Time.timeScale>0)
            {
                inkPending = false;
                CaptureInk();
                Save();
            }
        }

        // A bounded palette bitmap keeps the save cost independent of stroke count.
        // No disk paths, per-stroke objects, raycast targets or extra colliders.
        sealed class InkSurface
        {
            internal static readonly string[] Captions = {
                "M · писать синим       Shift + M · стереть пальцем       V · цвет",
                "M · писать красным       Shift + M · стереть пальцем       V · цвет",
                "M · писать зелёным       Shift + M · стереть пальцем       V · цвет"
            };
            static readonly Color32[] Colors = {
                new(0,0,0,0),new(17,42,71,243),new(134,30,23,243),new(15,69,50,243)
            };

            readonly Transform root;
            readonly Vector3 at;
            readonly Vector2 size;
            readonly int width,height,bits;
            readonly Color32[] pixels;
            readonly byte[] packed;
            Canvas layer;
            Texture2D map;
            internal bool dirty;

            internal InkSurface(Transform root,Vector3 at,Vector2 size,bool panel,string saved)
            {
                this.root = root;
                this.at = at;
                this.size = size;
                width = panel ? 240 : 208;
                height = panel ? 208 : 152;
                bits = panel ? 1 : 2;
                packed = new byte[width*height*bits/8];
                pixels = new Color32[width*height];
                if (string.IsNullOrEmpty(saved) || saved.Length > ((packed.Length+2)/3)*4) return;
                byte[] bytes;
                try { bytes = Convert.FromBase64String(saved); }
                catch (FormatException) { return; }
                if (bytes.Length > packed.Length) return;
                Array.Copy(bytes,packed,bytes.Length);
                int mask = (1<<bits)-1;
                for (int p=0;p<pixels.Length;p++)
                {
                    int k=p*bits;
                    pixels[p]=Colors[(packed[k>>3]>>(k&7))&mask];
                }
                Upload();
            }

            internal string Store()
            {
                dirty = false;
                int n=packed.Length;
                while(n>0 && packed[n-1]==0) n--;
                return n==0 ? "" : Convert.ToBase64String(packed,0,n);
            }

            internal void Dispose()
            {
                if (map) Destroy(map);
                if (layer) Destroy(layer.gameObject);
            }

            internal bool Target(Ray ray,int mask,Collider own,out Vector2Int point)
            {
                point=default;
                if (!root || !root.gameObject.activeInHierarchy) return false;
                float dot=Vector3.Dot(root.forward,ray.direction);
                if (dot<.37f) return false;
                float distance=Vector3.Dot(root.TransformPoint(at)-ray.origin,root.forward)/dot;
                if(distance<.06f || distance>1.9f) return false;
                Vector3 uv=root.InverseTransformPoint(ray.GetPoint(distance))-at;
                int x=Mathf.FloorToInt((uv.x/size.x+.5f)*width);
                int y=Mathf.FloorToInt((uv.y/size.y+.5f)*height);
                if (!Writable(x,y)) return false;
                if (Physics.Raycast(ray,out var hit,distance,mask,QueryTriggerInteraction.Ignore) &&
                    hit.collider!=own) return false;
                point=new(x,y);
                return true;
            }

            bool Writable(int x,int y)
            {
                if ((uint)x>=width || (uint)y>=height) return false;
                float u=((x+.5f)/width-.5f)*size.x, v=((y+.5f)/height-.5f)*size.y;
                if (bits==1)
                {
                    float h=Mathf.Abs(v);
                    if (Mathf.Abs(u)>.28f) return false; // side flanges and screws
                    return h>.235f || h>.060f && h<.113f; // gaps between three DIN rows
                }
                if (Mathf.Abs(v-.211f)<.025f &&
                    (Mathf.Abs(u-.118f)<.025f || Mathf.Abs(u-.289f)<.025f)) return false;
                return true;
            }

            internal bool Draw(Vector2Int from,Vector2Int to,byte ink)
            {
                // Densify quick strokes so no gaps are introduced by a long frame.
                int dx=to.x-from.x, dy=to.y-from.y;
                int count=Mathf.Max(1,Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dy)));
                int r=ink==0 ? 5 : 1;
                bool changed=false;
                for (int step=0;step<=count;step++)
                {
                    int cx=from.x+dx*step/count, cy=from.y+dy*step/count;
                    for (int i=-r;i<=r;i++)
                    for (int j=-r;j<=r;j++)
                    {
                        int x=cx+i,y=cy+j;
                        if (i*i+j*j>r*r || !Writable(x,y)) continue;
                        int p=y*width+x, k=p*bits, shift=k&7, index=k>>3;
                        int mask=((1<<bits)-1)<<shift;
                        byte value=(byte)((packed[index]&~mask) | (ink<<shift));
                        if (packed[index]==value) continue;
                        changed=true;
                        packed[index]=value;
                        pixels[p]=Colors[ink];
                    }
                }
                if (!changed) return false;
                dirty=true;
                Upload();
                return true;
            }

            void Upload()
            {
                if (!map)
                {
                    map = new Texture2D(width,height,TextureFormat.RGBA32,false)
                        {name="Штрихи маркера",wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear};
                    layer = new GameObject("Пометки мастера",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                    layer.renderMode=RenderMode.WorldSpace;
                    var rect=(RectTransform)layer.transform;
                    rect.SetParent(root,false);
                    rect.localPosition=at;
                    rect.sizeDelta=new(width,height);
                    rect.localScale=new(size.x/width,size.y/height,.001f);
                    var image=new GameObject("Чернила",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                    image.transform.SetParent(rect,false);
                    image.rectTransform.sizeDelta=rect.sizeDelta;
                    image.raycastTarget=false;
                    image.texture=map;
                }
                map.SetPixels32(pixels);
                map.Apply(false,false);
            }
        }
    }
}
