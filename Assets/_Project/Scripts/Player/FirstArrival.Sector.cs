using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        Transform hallModel;
        readonly Collider[] cableCovers = new Collider[2];
        Transform lockedCover;
        float shakeLeft;
        MeshRenderer[] hallRenderers, shopRenderers;
        bool hidePost, hideShop;
        Camera clippedView;
        float savedFar;

        // The closed leaves are opaque, including the black backing of the
        // narrow vision slots. Never disable the door, lights or physics.
        void PrepareOcclusion(Transform hall)
        {
            var covered = new System.Collections.Generic.List<MeshRenderer>();
            foreach (var mesh in hall.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mesh.enabled || mesh.forceRenderingOff || mesh.name is "Fixed09" or "Passage") continue;
                // No sunlight falls on this side of the concrete bulkhead. The
                // car and booth do not belong in the sea's cascaded shadow map.
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                covered.Add(mesh);
            }
            hallRenderers=covered.ToArray();
            RenderPipelineManager.beginCameraRendering += CullSector;
            RenderPipelineManager.endCameraRendering += RestoreClip;
        }

        void CullSector(ScriptableRenderContext context, Camera camera)
        {
            if (!player || !swingDoor || !hallModel) return;
            if (camera!=player.View && camera.cameraType!=CameraType.SceneView) return;
            bool closed = camera==player.View && swingDoor.OpenFraction<=0;
            float z=camera.transform.position.z-hallModel.position.z;
            bool outside = closed && z<-.4f;
            if (shopRenderers==null)
            {
                var art=session.Opening.GetComponentInChildren<C07Workshop>(true);
                if (!art) art=hallModel.parent.parent.GetComponentInChildren<C07Workshop>(true);
                if (art) shopRenderers=art.GetComponentsInChildren<MeshRenderer>(true);
            }
            Occlude(shopRenderers,outside,ref hideShop);
            Occlude(hallRenderers,closed && z>.27f,ref hidePost);
            // The coast extends much farther than the last visible light behind the gates.
            if (outside && camera.farClipPlane>28f && !clippedView)
            {
                savedFar=camera.farClipPlane;
                clippedView=camera;
                camera.farClipPlane=28f;
            }
        }

        static void Occlude(MeshRenderer[] group,bool hidden,ref bool previous)
        {
            if (group==null || hidden==previous) return;
            previous=hidden;
            foreach (var renderer in group) if (renderer) renderer.forceRenderingOff=hidden;
        }

        void RestoreClip(ScriptableRenderContext context, Camera camera)
        {
            if (!clippedView || camera!=clippedView) return;
            clippedView.farClipPlane=savedFar;
            clippedView=null;
        }

        void ReleaseOcclusion()
        {
            RenderPipelineManager.beginCameraRendering -= CullSector;
            RenderPipelineManager.endCameraRendering -= RestoreClip;
            RestoreClip(default,clippedView);
            Occlude(shopRenderers,false,ref hideShop);
            Occlude(hallRenderers,false,ref hidePost);
        }

        void Passage(Transform hall)
        {
            // Dimensions in the local frame of the C-07 door, matching sector.py.
            const float west = -5.6f, east = 3.6f, axis = -4.88f;
            void Bound(string name, Vector3 at, Vector3 size) =>
                Group(name,hall,at).gameObject.AddComponent<BoxCollider>().size=size;
            Bound("Площадка",new(-1,-.1f,-3.56f),new(9.44f,.2f,6.96f));
            Bound("Западная решётка",new(west,1.6f,axis),new(.172f,3.2f,4.27f));
            // The first flight rises beside the belt, just beyond the folding grille.
            Bound("Восточная решётка",new(2.85f,1.6f,axis),new(.172f,3.2f,4.27f));
            Bound("Опора моста",new(east-.02f,1.69f,-1.56f),new(.23f,3.38f,2.87f));
            Bound("Стояк",new(3.207f,1.7f,-2.398f),new(.352f,3.4f,.385f));
            Bound("Пост • бетон",new(-4.08f,1.67f,-.16f),new(3.08f,3.35f,.14f));
            Bound("Левая щека",new(-3.72f,1.58f,-7.04f),new(3.96f,3.16f,.236f));
            Bound("Правая щека",new(2.72f,1.58f,-7.04f),new(1.96f,3.16f,.236f));
            Bound("Свод лифта",new(0,3.08f,-7.04f),new(3.62f,.78f,.236f));
            const string path = "SectorC/";
            var surface = new Material(Resources.Load<Shader>(path+"ServiceHall"));
            palette.Add(surface);
            surface.SetTexture("_Concrete",Resources.Load<Texture>(path+"concrete_wall_009_diff_1k"));
            surface.SetTexture("_Tooling",Resources.Load<Texture>(path+"metal_plate_02_diff_1k"));
            surface.SetTexture("_Pore",Resources.Load<Texture>(path+"concrete_wall_009_nor_gl_1k"));
            surface.SetTexture("_Grain",Resources.Load<Texture>(path+"metal_plate_02_nor_gl_1k"));
            hallModel=Instantiate(Resources.Load<GameObject>(path+"ServiceHall"),hall,false).transform;
            hallModel.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            hallModel.name="Переход А1";
            foreach(var part in hallModel.GetComponentsInChildren<MeshRenderer>())
            {
                part.sharedMaterial=surface;
                part.reflectionProbeUsage=ReflectionProbeUsage.Off;
                part.lightProbeUsage=LightProbeUsage.Off;
                part.shadowCastingMode=ShadowCastingMode.Off;
            }
            var hatch=hallModel.Find("TrunkCover");
            for (int i=0;i<2;i++)
            {
                var panel=i==0?hatch:Instantiate(hatch,hallModel,false);
                panel.localPosition=new(3.363f,1.462f,-.736f-i*1.004f);
                var hit=panel.gameObject.AddComponent<BoxCollider>();
                hit.center=Vector3.zero;
                hit.size=new(.066f,1.406f,.79f);
                cableCovers[i]=hit;
            }
            WarmPool(hall, new(-4.06f,2.65f,-1.44f),1.46f,3.6f);
            WarmPool(hall, new(0,2.45f,-.52f),.67f,1.97f);
            var ceiling=Group("Дежурный свет",hall,new(-1.25f,3.08f,axis)).gameObject.AddComponent<Light>();
            ceiling.color=new(.81f,.868f,1);
            ceiling.range=5.7f;
            ceiling.intensity=1.23f;
            DispatchPost(hall);
        }

        void FactoryDoor(Transform hall)
        {
            var fixedLeaf=hallModel.Find("Fixed09");
            fixedLeaf.localPosition=Vector3.back*.1f;
            var stop=fixedLeaf.gameObject.AddComponent<BoxCollider>();
            stop.center=new(-.512f,1.14f,0);
            stop.size=new(.316f,2.28f,.078f);
            var panel=swingDoor.GetComponent<BoxCollider>();
            var size=panel.size;
            size.z=1.024f;
            panel.size=size;
            var center=panel.center;
            center.z=.517f;
            panel.center=center;
            var face=hallModel.Find("Door09");
            face.SetParent(swingDoor.transform,false);
            face.SetLocalPositionAndRotation(new(0,0,.678f),Quaternion.Euler(0,90,0));
            doorLever=hallModel.Find("Lever09");
            doorLever.SetParent(face,false);
            doorLever.SetLocalPositionAndRotation(new(-.179f,1.173f,0),Quaternion.identity);
            Mark(hall,"C-07",new(0,2.798f,-.311f),.78f,true);
            PrepareOcclusion(hall);
        }

        string HallPrompt(Collider target)
        {
            if(target==cableCovers[0] || target==cableCovers[1]) return "Проверить крышку";
            return PostPrompt(target);
        }

        bool UseHall(Collider target)
        {
            if (target==cableCovers[0] || target==cableCovers[1])
            {
                if(lockedCover) lockedCover.localRotation=Quaternion.identity;
                lockedCover=target.transform;
                shakeLeft=.34f;
                WorkshopAudio.Play(WorkshopSound.LatchSnap,.36f,lockedCover.position);
                Notify("Заперто");
                return true;
            }
            if(PostPrompt(target)==null)return false;
            UsePost(target);
            return true;
        }

        void TickHall()
        {
            TickPost();
            if(shakeLeft<=0 || !lockedCover)return;
            shakeLeft=Mathf.Max(0,shakeLeft-Time.deltaTime);
            lockedCover.localRotation=Quaternion.Euler(0,Mathf.Sin(shakeLeft*61f)*shakeLeft*2.7f,0);
        }

        // A zero bit mask preserves supply on profiles made before the switchboard.
        internal bool Circuit(int index) => (state.isolatedFeeds & (1<<index))==0;
        void SetCircuit(int index,bool on)
        {
            if (Circuit(index)==on) return;
            if (on) state.isolatedFeeds &= ~(1<<index);
            else state.isolatedFeeds |= 1<<index;
            if(index==0) session.Opening.SetLightingFeed(on,ref state.suspendedLights);
            if(index==2) session.Opening.SetOutletFeed(on);
            Save();
        }
    }
}
