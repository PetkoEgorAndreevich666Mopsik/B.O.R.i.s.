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
        bool postEnter, postPass, postAccess, postInspect, coverBlocked;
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
            // Pigment, cavity bake and finish are packed per vertex. Use one
            // shared material for all opaque parts, even on the moving leaves.
            var finish = new Material(Resources.Load<Shader>("C07Dispatch/PostFinish"));
            palette.Add(finish);
            finish.SetTexture("_Steel",Resources.Load<Texture>("SectorC/metal_plate_02_diff_1k"));
            finish.SetTexture("_Normal",Resources.Load<Texture>("SectorC/metal_plate_02_nor_gl_1k"));
            finish.SetTexture("_Stone",Resources.Load<Texture>("SectorC/concrete_wall_009_diff_1k"));
            finish.SetTexture("_Pore",Resources.Load<Texture>("SectorC/concrete_wall_009_nor_gl_1k"));
            finish.SetTexture("_Oak",Resources.Load<Texture>("C07Surfaces/OakColor"));
            finish.SetTexture("_Hide",Resources.Load<Texture>("C07Console/Enamel"));
            var glass = PostGlass();
            foreach (var piece in post.GetComponentsInChildren<MeshRenderer>())
            {
                var mats=piece.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                    mats[i] = mats[i] && mats[i].name.Contains("_Ice_") ? glass : finish;
                piece.sharedMaterials=mats;
            }

            postDoor = post.Find("Door");
            postLever = post.Find("Lever");
            var hinge = Group("Ось ручки",postDoor,new(-.055f,1.11f,-1.006f));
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

            PostBox(post, new(-5.055f,1.47f,-1.52f),new(.085f,2.94f,2.60f));
            PostBox(post, new(-3.4f,1.46f,-2.78f),new(3.2f,2.92f,.069f));
            PostBox(post, new(-1.18f,1.46f,-1.887f),new(.07f,2.92f,.607f));
            PostBox(post, new(-1.18f,1.46f,-.393f),new(.07f,2.92f,.348f));
            var bay = Group("Скос",post,new(-1.49f,0,-2.47f));
            bay.localRotation = Quaternion.Euler(0,-45,0);
            PostBox(bay,new(0,.511f,0),new(.9f,1.025f,.072f));
            PostBox(bay,new(0,2.235f,0),new(.9f,1.445f,.064f));
            for (int side=-1;side<=1;side+=2)
                PostBox(bay,new(side*.365f,1.265f,0),new(.16f,.49f,.07f));
            // Follow the return of the counter. A single broad box here
            // prevents stepping back from the breaker to clear the door.
            PostBox(post,new(-3.59f,.41f,-2.465f),new(2.84f,.82f,.554f));
            PostBox(post,new(-1.464f,.41f,-1.978f),new(.50f,.82f,.376f));
            var elbow=Group("Срез дубовой стойки",post,new(-1.94f,.41f,-1.996f));
            elbow.localRotation=Quaternion.Euler(0,-41,0);
            PostBox(elbow,new(0,0,-.272f),new(.609f,.82f,.544f));
            PostBox(post,new(-3.925f,.493f,-1.77f),new(.751f,.986f,.756f));
            postDoorHit = PostBox(postDoor,new(-.055f,1.1f,-.536f),new(.067f,2.19f,1.01f));
            // Aligned proxy keeps the bevel and the open pass-through free.
            var grip = Group("Приёмное окошко", postHatch, Vector3.zero);
            grip.localRotation = Quaternion.Euler(0,-45,0);
            postHatchHit = PostBox(grip,new(0,-.229f,0),new(.56f,.433f,.044f));
            postShutterHit = PostBox(postShutter,new(-.381f,0,0),new(.756f,.661f,.036f));
            // Three clear slots leave the real red toggles exposed. The plate
            // can still be taken by any of its four rails or either stile.
            postPlateHit = PostBox(postPlate,new(0,.087f,-.18f),new(.57f,.063f,.012f));
            PostBox(postPlate,new(0,-.087f,-.18f),new(.57f,.063f,.012f));
            for (int sign=-1;sign<=1;sign+=2)
            {
                PostBox(postPlate,new(0,sign*.267f,-.18f),new(.57f,.080f,.012f));
                PostBox(postPlate,new(sign*.315f,0,-.18f),new(.062f,.614f,.013f));
            }
            var cabinet = post.Find("Box").localPosition;
            PostBox(post,cabinet + Vector3.back*.079f,new(.81f,.712f,.16f));
            for(int i=0;i<3;i++)
            {
                postKeys[i] = post.Find("Breaker"+i);
                postSwitches[i] = PostBox(postKeys[i],new(0,0,-.013f),new(.083f,.062f,.041f));
                postThrow[i] = Circuit(i) ? 1 : 0;
            }
            Sign(post,"C-07",cabinet+Vector3.up*.487f,.40f,new Color(.72f,.61f,.47f));
            PreparePostAudio();
            TickPost();
        }

        Material PostGlass()
        {
            var m=Paint(0x575D63);
            m.name = "Пост • стекло";
            m.color = new Color(.31f,.36f,.40f,.105f);
            m.SetFloat("_Smoothness",.81f);
            m.SetFloat("_Surface",1);
            m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite",0);
            m.SetOverrideTag("RenderType","Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("ShadowCaster",false);
            m.renderQueue=3000;
            return m;
        }

        string PostPrompt(Collider target)
        {
            if (!target || !post) return null;
            if (target==postDoorHit) return postEnter ? "Закрыть диспетчерскую" : "Открыть диспетчерскую";
            if (target==postHatchHit) return postPass ? "Опустить окошко" : "Поднять окошко";
            if (target==postShutterHit && coverBlocked)
                return postAccess ? "Шаг назад · отменить открытие" : "Отойдите от дверцы · открыть";
            if (target==postShutterHit)
                return postInspect || postPlateT>0 ? "Установить панель" : postAccess ? "Закрыть щиток" : "Открыть щиток C-07";
            if (postCoverT<.99f) return null;
            if (target.transform==postPlate) return postInspect ? "Установить панель" : "Снять монтажную панель";
            for (int i=0;i<3;i++)
                if (target==postSwitches[i]) return PostGroups[i]+(Circuit(i) ? " · отключить" : " · включить");
            return null;
        }

        void UsePost(Collider target)
        {
            if (PostPrompt(target)==null) return;
            if (target==postDoorHit) { postEnter=!postEnter; return; }
            else if (target==postHatchHit) postPass=!postPass;
            else if (target==postShutterHit)
            {
                if (postPlateT>0 || postInspect) postInspect=false;
                else { postAccess=!postAccess; return; }
            }
            else if (target.transform==postPlate) postInspect=!postInspect;
            else
            {
                for (int i=0;i<3;i++)
                    if (target==postSwitches[i])
                    {
                        SetCircuit(i,!Circuit(i));
                        PlayBreaker(i);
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
                float x = cabinet ? p.x-Mathf.Clamp(p.x,-.76f,0) : p.x+.055f;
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
            float previous = postDoorT;
            float next = Mathf.MoveTowards(postDoorT, postEnter ? 1 : 0, dt*DoorRate);
            var swing = Quaternion.Euler(0,-90*PostEase(Mathf.InverseLerp(HandleTravel,1,next)),0);
            if (postDoorT!=next && CanSwing(postDoor,swing,false))
            {
                postDoorT=next;
                postDoor.localRotation=swing;
            }
            entrySounds.Follow(previous, postDoorT);
            postLever.localRotation=Quaternion.Euler(-19*PostEase(postDoorT/HandleTravel)*(1-PostEase((postDoorT-.18f)/.35f)),0,0);
            postHatchT=Mathf.MoveTowards(postHatchT,postPass?1:0,dt*1.9f);
            postHatch.localRotation=Quaternion.AngleAxis(-75*PostEase(postHatchT),new Vector3(1,0,1).normalized);
            previous = postCoverT;
            float cover = Mathf.MoveTowards(postCoverT,postAccess?1:0,dt*CoverRate);
            var pivot = Quaternion.Euler(0,-165*PostEase(Mathf.InverseLerp(LockTravel,1,cover)),0);
            coverBlocked = postCoverT!=cover && !CanSwing(postShutter,pivot,true);
            if (postCoverT!=cover && !coverBlocked)
            {
                postCoverT=cover;
                postShutter.localRotation=pivot;
            }
            coverSounds.Follow(previous, postCoverT);
            postLatch.localRotation=Quaternion.Euler(0,0,-90*PostEase(postCoverT/LockTravel));
            postPlateT=Mathf.MoveTowards(postPlateT, postInspect?1:0,dt*1.58f);
            // Clear all toggle caps before moving across to the two parking studs.
            float lateral=PostEase(Mathf.InverseLerp(.23f,.76f,postPlateT));
            float depth=.128f*PostEase(postPlateT/.23f)-.288f*PostEase((postPlateT-.76f)/.24f);
            postPlate.localPosition=postPlateHome+Vector3.back*depth+Vector3.left*(.955f*lateral);
            for (int i=0;i<3;i++)
            {
                postSwitches[i].enabled=postCoverT>=.99f;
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
