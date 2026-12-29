using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // The booth model is in the hall's frame. Its movable meshes have authored, local pivots.
        Transform post, postDoor, postLever, postHatch, postShutter, postLatch, postPlate, postHour, postMinute;
        Collider postDoorHit, postHatchHit, postShutterHit, postPlateHit;
        readonly Collider[] postSwitches = new Collider[3];
        readonly Transform[] postKeys = new Transform[3];
        readonly float[] postThrow = new float[3];
        CoastalWeather postTime;
        bool postEnter, postPass, postAccess, postInspect;
        float postDoorT, postHatchT, postCoverT, postPlateT;
        Vector3 postPlateHome;
        static readonly string[] PostGroups = { "Освещение", "Терминал", "Розетки" };

        static BoxCollider PostBox(Transform parent, Vector3 center, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        void DispatchPost(Transform hall)
        {
            if (post) return;
            var model = Resources.Load<GameObject>("C07Dispatch/Post");
            if (!model) return;
            post = Instantiate(model, hall, false).transform;
            post.name = "C-07 • Диспетчерская";
            post.SetLocalPositionAndRotation(new(-1.16f,0,0), Quaternion.identity);
            var finishes = new Dictionary<Material, Material>();
            var enamel = Resources.Load<Texture>("C07Console/Enamel");
            foreach (var piece in post.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = piece.sharedMaterials;
                for (int i=0; i<mats.Length; ++i)
                {
                    var original = mats[i];
                    if (!original) continue;
                    if (!finishes.TryGetValue(original, out var finish))
                        finishes[original] = finish = PostFinish(original.name, enamel);
                    // The cream enamel is shared by the dial, breaker caps and
                    // desk lamp. Only the clock picks up the corridor reflection.
                    if (piece.name == "Time" && original.name.Contains("_Cream_"))
                    {
                        var face = new Material(finish) { name = "Пост • эмаль циферблата" };
                        face.EnableKeyword("_EMISSION");
                        face.SetColor("_EmissionColor",new Color(.36f,.269f,.169f));
                        palette.Add(face);
                        finish = face;
                    }
                    mats[i] = finish;
                }
                piece.sharedMaterials = mats;
            }

            postDoor = post.Find("Door");
            postLever = post.Find("Lever");
            // A satin grip catches the warm light above C-07 even when seen
            // edge-on from the lift. Leave the nickel on the hinges dark.
            var gripMetal = postLever.GetComponent<MeshRenderer>();
            var brushed = new Material(gripMetal.sharedMaterial) { name="Пост • сатинированная ручка" };
            brushed.color=new Color32(184,161,128,255);
            brushed.SetFloat("_Metallic",.32f);
            brushed.SetFloat("_Smoothness",.53f);
            brushed.EnableKeyword("_EMISSION");
            brushed.SetColor("_EmissionColor",new Color(.047f,.032f,.018f));
            palette.Add(brushed);
            gripMetal.sharedMaterial=brushed;
            var hinge = Group("Ось ручки",postDoor,new(-.037f,1.11f,-1.025f));
            postLever.SetParent(hinge,true);
            postLever = hinge;
            postHatch = post.Find("Hatch");
            postShutter = post.Find("Shutter");
            postLatch = post.Find("Latch");
            postLatch.SetParent(postShutter, true);
            postPlate = post.Find("Apron");
            postPlateHome = postPlate.localPosition;
            postTime = post.GetComponentInParent<CoastalWeather>() ?? FindAnyObjectByType<CoastalWeather>();
            postHour = post.Find("Hours");
            postMinute = post.Find("Minutes");

            PostBox(post, new(-4.254f,1.47f,-1.52f),new(.085f,2.94f,2.61f));
            PostBox(post, new(-3.0f,1.46f,-2.78f),new(2.42f,2.92f,.069f));
            PostBox(post, new(-1.18f,1.46f,-1.887f),new(.07f,2.92f,.607f));
            PostBox(post, new(-1.18f,1.46f,-.38f),new(.07f,2.92f,.37f));
            var bay = Group("Скос",post,new(-1.49f,0,-2.47f));
            bay.localRotation = Quaternion.Euler(0,-45,0);
            PostBox(bay,new(0,.511f,0),new(.9f,1.025f,.072f));
            PostBox(bay,new(0,2.235f,0),new(.9f,1.445f,.064f));
            for (int side=-1;side<=1;side+=2)
                PostBox(bay,new(side*.365f,1.265f,0),new(.16f,.49f,.07f));
            PostBox(post,new(-3.16f,.41f,-2.407f),new(2.1f,.82f,.683f));
            PostBox(post,new(-1.66f,.41f,-1.96f),new(.91f,.82f,.562f));
            PostBox(post,new(-3.14f,.48f,-1.62f),new(.665f,.961f,.713f));
            postDoorHit = PostBox(postDoor,new(-.037f,1.1f,-.536f),new(.067f,2.19f,1.064f));
            // Aligned proxy keeps the bevel and the open pass-through free.
            var grip = Group("Приёмное окошко", postHatch, Vector3.zero);
            grip.localRotation = Quaternion.Euler(0,-45,0);
            postHatchHit = PostBox(grip,new(0,-.224f,0),new(.565f,.45f,.044f));
            postShutterHit = PostBox(postShutter,new(-.381f,0,0),new(.756f,.661f,.036f));
            postPlateHit = PostBox(postPlate,new(0,0,-.181f),new(.691f,.625f,.022f));
            PostBox(post,new(-2.28f,1.51f,-.286f),new(.804f,.712f,.144f));
            for(int i=0;i<3;i++)
            {
                postKeys[i] = post.Find("Breaker"+i);
                postSwitches[i] = PostBox(postKeys[i],new(0,0,-.015f),new(.104f,.08f,.05f));
                postThrow[i] = Circuit(i) ? 1 : 0;
            }
            Sign(post,"C-07",new(-2.28f,2.026f,-.246f),.445f,new Color(.23f,.165f,.125f));
            TickPost();
        }

        Material PostFinish(string id, Texture enamel)
        {
            var fields = id.Split('_');
            string kind = fields.Length > 1 ? fields[1] : "";
            if (kind is "Wall" or "Oak")
            {
                var existing=Resources.Load<Material>("C07Surfaces/"+kind);
                if (existing)
                {
                    var finish = new Material(existing);
                    palette.Add(finish);
                    finish.color = kind=="Wall" ? new Color(.71f,.77f,.83f) : new Color(.79f,.81f,.8f);
                    return finish;
                }
            }
            var m = Paint(0x494542);
            m.name = id;
            if (fields.Length>=5 && ColorUtility.TryParseHtmlString("#"+fields[2],out var tint))
            {
                m.color = tint;
                if (int.TryParse(fields[3], out int metal)) m.SetFloat("_Metallic",.01f*metal);
                if (int.TryParse(fields[4], out int gloss)) m.SetFloat("_Smoothness",.01f*gloss);
            }
            if (kind is "Rail" or "Slate" or "Iron" or "Hide" or "Ochre")
            {
                m.SetTexture("_BaseMap", enamel);
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap",enamel);
                m.SetColor("_EmissionColor",m.color.linear*(kind is "Rail" or "Slate" ? .16f : .047f));
            }
            if (kind == "Ice")
            {
                m.color = new Color(.36f,.44f,.47f,.15f);
                m.SetFloat("_Surface",1);
                m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite",0);
                m.SetOverrideTag("RenderType","Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetShaderPassEnabled("ShadowCaster",false);
                m.renderQueue=3000;
            }
            else if(kind=="Light")
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",m.color.linear*2.1f);
            }
            return m;
        }

        string PostPrompt(Collider target)
        {
            if (!target || !post) return null;
            if (target==postDoorHit) return postEnter ? "Закрыть диспетчерскую" : "Открыть диспетчерскую";
            if (target==postHatchHit) return postPass ? "Опустить окошко" : "Поднять окошко";
            if (target==postShutterHit)
                return postInspect || postPlateT>0 ? "Установить панель" : postAccess ? "Закрыть щиток" : "Открыть щиток C-07";
            if (postCoverT<.99f) return null;
            if (target==postPlateHit) return postInspect ? "Установить панель" : "Снять монтажную панель";
            for (int i=0;i<3;i++)
                if (target==postSwitches[i]) return PostGroups[i]+(Circuit(i) ? " · отключить" : " · включить");
            return null;
        }

        void UsePost(Collider target)
        {
            if (PostPrompt(target)==null) return;
            if (target==postDoorHit) postEnter=!postEnter;
            else if (target==postHatchHit) postPass=!postPass;
            else if (target==postShutterHit)
            {
                if (postPlateT>0 || postInspect) postInspect=false;
                else postAccess=!postAccess;
            }
            else if (target==postPlateHit) postInspect=!postInspect;
            else
            {
                for (int i=0;i<3;i++)
                    if (target==postSwitches[i])
                    {
                        SetCircuit(i,!Circuit(i));
                        WorkshopAudio.Play(WorkshopSound.LeverPress,.44f,target.bounds.center);
                        return;
                    }
            }
            WorkshopAudio.Play(WorkshopSound.LatchSnap,.28f,target.bounds.center);
        }

        static float PostEase(float t) => Mathf.SmoothStep(0,1,t);

        // Stop an approaching leaf at the character capsule. Reversing is always possible.
        bool CanSwing(Transform hinge, Quaternion next, bool cabinet)
        {
            float Distance(Vector3 p)
            {
                float x = cabinet ? p.x-Mathf.Clamp(p.x,-.76f,0) : p.x+.037f;
                float z = cabinet ? p.z : p.z-Mathf.Clamp(p.z,-1.066f,0);
                return x*x+z*z;
            }
            var delta = player.transform.position - hinge.position;
            float proposed = Distance(Quaternion.Inverse(hinge.parent.rotation*next)*delta);
            return proposed > (cabinet ? .111f : .132f) ||
                proposed >= Distance(Quaternion.Inverse(hinge.rotation)*delta);
        }

        void TickPost()
        {
            if (!post) return;
            float dt = Mathf.Min(Time.deltaTime,.06f);
            float hour = postTime ? postTime.Hour : 18.5f;
            postHour.localRotation = Quaternion.Euler(0,0,-hour*30);
            postMinute.localRotation = Quaternion.Euler(0,0,-hour*360);
            float next = Mathf.MoveTowards(postDoorT, postEnter ? 1 : 0, dt*1.38f);
            var swing = Quaternion.Euler(0,-90*PostEase(Mathf.InverseLerp(.16f,1,next)),0);
            if (postDoorT!=next && CanSwing(postDoor,swing,false))
            {
                postDoorT=next;
                postDoor.localRotation=swing;
                if (next==0) WorkshopAudio.Play(WorkshopSound.FrameCatch,.22f,postDoor.position);
            }
            postLever.localRotation=Quaternion.Euler(-19*PostEase(postDoorT/.16f)*(1-PostEase((postDoorT-.18f)/.35f)),0,0);
            postHatchT=Mathf.MoveTowards(postHatchT,postPass?1:0,dt*1.9f);
            postHatch.localRotation=Quaternion.AngleAxis(-75*PostEase(postHatchT),new Vector3(1,0,1).normalized);
            float cover = Mathf.MoveTowards(postCoverT,postAccess?1:0,dt*1.66f);
            var pivot = Quaternion.Euler(0,-125*PostEase(Mathf.InverseLerp(.24f,1,cover)),0);
            if (postCoverT!=cover && CanSwing(postShutter,pivot,true))
            {
                postCoverT=cover;
                postShutter.localRotation=pivot;
                if (cover==0) WorkshopAudio.Play(WorkshopSound.FrameCatch,.16f,postShutter.position);
            }
            postLatch.localRotation=Quaternion.Euler(0,0,-90*PostEase(postCoverT/.24f));
            postPlateT=Mathf.MoveTowards(postPlateT, postInspect?1:0,dt*1.58f);
            // Clear all toggle caps before moving across to the two parking studs.
            float lateral=PostEase(Mathf.InverseLerp(.23f,.76f,postPlateT));
            float depth=.128f*PostEase(postPlateT/.23f)-.288f*PostEase((postPlateT-.76f)/.24f);
            postPlate.localPosition=postPlateHome+Vector3.back*depth+Vector3.left*(.955f*lateral);
            for (int i=0;i<3;i++)
            {
                postThrow[i]=Mathf.MoveTowards(postThrow[i],Circuit(i)?1:0,dt*11);
                postKeys[i].localRotation=Quaternion.Euler(Mathf.Lerp(-30,30,postThrow[i]),0,0);
            }
        }

        void DisposePost()
        {
            if (post) Destroy(post.gameObject);
        }
    }
}
