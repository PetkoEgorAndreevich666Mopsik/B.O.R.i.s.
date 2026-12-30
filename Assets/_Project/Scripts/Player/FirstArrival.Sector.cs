using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        Transform hallModel;
        readonly Collider[] cableCovers = new Collider[2];
        Transform lockedCover;
        Vector3 seatedCover;
        float shakeLeft;
        MeshRenderer[] hallRenderers, shopRenderers;
        bool hidePost, hideShop;
        Camera clippedView;
        float savedFar;

        // The door itself stays visible from both sides, even when the rest
        // of the hall lies outside the view through its two windows.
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
            bool closed = camera==player.View && swingDoor.BlocksView(camera);
            float z=camera.transform.position.z-hallModel.position.z;
            bool inShaft = camera==player.View && Riding && z < -7.15f;
            bool outside = inShaft || (closed && z<-.4f);
            if (shopRenderers==null)
            {
                var art=session.Opening.GetComponentInChildren<C07Workshop>(true);
                if (!art) art=hallModel.parent.parent.GetComponentInChildren<C07Workshop>(true);
                if (art) shopRenderers=art.GetComponentsInChildren<MeshRenderer>(true);
            }
            Occlude(shopRenderers,outside,ref hideShop);
            Occlude(hallRenderers,closed && z>.27f,ref hidePost);
            // The coast extends much farther than the last visible light behind the gates.
            // The end wall at -43 m has to stay inside the frustum even
            // from the opposite grille, or the sea skybox appears behind it.
            // During the descent only the cabin and the blind shaft can be
            // seen. Restore the whole landing before its lintel starts rising.
            // The furthest cabin diagonal, including the guide track, is < 7 m.
            float interiorDepth=inShaft ? 7f : 50f;
            if (outside && camera.farClipPlane>interiorDepth && !clippedView)
            {
                savedFar=camera.farClipPlane;
                clippedView=camera;
                camera.farClipPlane=interiorDepth;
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
            const float west = -6.4f, east = 3.6f, axis = -4.88f;
            void Bound(string name, Vector3 at, Vector3 size) =>
                Group(name,hall,at).gameObject.AddComponent<BoxCollider>().size=size;
            Bound("Площадка",new(-1.4f,-.1f,-3.56f),new(10.24f,.2f,6.96f));
            Bound("Западная решётка",new(west,1.6f,axis),new(.172f,3.2f,4.27f));
            // The first flight rises beside the belt, just beyond the folding grille.
            Bound("Восточная решётка",new(2.85f,1.6f,axis),new(.172f,3.2f,4.27f));
            Bound("Опора моста",new(east-.02f,1.69f,-1.607f),new(.23f,3.38f,2.776f));
            var riser = Group("Стояк",hall,new(2.637f,1.72f,-2.43f)).gameObject.AddComponent<CapsuleCollider>();
            riser.height=3.44f;
            riser.radius=.209f;
            Bound("Правый угол",new(3.341f,1.7f,-.297f),new(.242f,3.4f,.153f));
            Bound("Пост • бетон",new(-4.48f,1.67f,-.145f),new(3.88f,3.35f,.148f));
            Bound("Левая щека",new(-4.08f,1.58f,-7.04f),new(4.48f,3.16f,.236f));
            Bound("Правая щека",new(2.38f,1.58f,-7.04f),new(1.10f,3.16f,.236f));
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
            // Duplicate the artwork before adding any colliders to the original.
            var second=Instantiate(hatch,hallModel,false);
            for (int i=0;i<2;i++)
            {
                var panel=i==0?hatch:second;
                panel.localPosition=new(3.363f,1.462f,-.940f-i*1.025f);
                var hit=panel.gameObject.AddComponent<BoxCollider>();
                hit.center=Vector3.zero;
                hit.size=new(.066f,1.406f,.79f);
                cableCovers[i]=hit;
            }
            WarmPool(hall, new(-4.36f,2.65f,-1.44f),1.72f,3.86f);
            WarmPool(hall, new(0,2.45f,-.52f),.67f,1.97f);
            // Match the three caged lights carried by the central cable tray.
            // Only the actor, carried case and separate props need realtime lights.
            for (int i=-1;i<=1;i++)
            {
                var ceiling=Group("Дежурный свет",hall,new(i*2.2f,3.006f,axis)).gameObject.AddComponent<Light>();
                ceiling.color=new(.9f,.922f,1);
                ceiling.range=4.64f;
                ceiling.intensity=i==0?.82f:.63f;
                ceiling.type=LightType.Spot;
                ceiling.spotAngle=119;
                ceiling.innerSpotAngle=58;
                ceiling.transform.localRotation=Quaternion.Euler(90,0,0);
            }
            PrepareHallAudio();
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
            if (!InstallEntry(face,fixedLeaf,stop))
                Mark(hall,"C-07",new(0,2.798f,-.311f),.78f,true);
            PrepareOcclusion(hall);
        }

        string HallPrompt(Collider target)
        {
            if (target && target == wingHandle && state.unlocked)
                return state.serviceWingOpen ? "Закрыть малую створку" : "Снять запор и открыть створку";
            if(target==cableCovers[0] || target==cableCovers[1]) return "Проверить крышку";
            return PostPrompt(target);
        }

        bool UseHall(Collider target)
        {
            if (target && target == wingHandle && state.unlocked)
            {
                state.serviceWingOpen = !state.serviceWingOpen;
                blockedWing = false;
                WorkshopAudio.Play(WorkshopSound.LeverPress,.27f,wingHandle.bounds.center);
                Save();
                return true;
            }
            if (target==cableCovers[0] || target==cableCovers[1])
            {
                if(lockedCover) lockedCover.SetLocalPositionAndRotation(seatedCover,Quaternion.identity);
                lockedCover=target.transform;
                seatedCover=lockedCover.localPosition;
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
            TickServiceWing();
            TickPost();
            TickHallAudio();
            if(shakeLeft<=0 || !lockedCover)return;
            shakeLeft=Mathf.Max(0,shakeLeft-Time.deltaTime);
            // The hinge pins sit behind the right folded edge. The key end
            // has a few millimetres of play before it meets the keeper.
            var pin=new Vector3(-.04f,0,.39f);
            float play=Mathf.Sin((.34f-shakeLeft)*61f)*shakeLeft*1.75f;
            var swing=Quaternion.Euler(0,play,0);
            lockedCover.SetLocalPositionAndRotation(seatedCover+(pin-swing*pin),swing);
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
