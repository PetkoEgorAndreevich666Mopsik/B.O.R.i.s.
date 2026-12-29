using System.Collections;
using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        void MakeBleedValve()
        {
            AudioClip AirClip(float duration,bool vent)
            {
                const int rate=24000;
                float[] pcm=new float[(int)(duration*rate)];
                var random=new System.Random(5371);
                float low=0, band=0;
                for(int i=0;i<pcm.Length;i++)
                {
                    float t=i/(float)pcm.Length;
                    float noise=2*(float)random.NextDouble()-1;
                    low+=.041f*(noise-low);
                    band+=(vent ? .81f : .06f+t*.134f)*(noise-band);
                    float envelope=vent ? Mathf.Exp(-t*5)*Mathf.SmoothStep(0,1,34*t)
                        : (.18f+.8f*t*t)*Mathf.SmoothStep(0,1,t*6);
                    pcm[i]=envelope*(vent ? band-low : band*.8f+low*.9f)*Mathf.Min(1,(1-t)*15);
                }
                var clip=AudioClip.Create(vent?"Сброс воздуха":"Дальний участок",pcm.Length,1,rate,false);
                clip.SetData(pcm,0);
                owned.Add(clip);
                return clip;
            }
            air=IntakeNode("Выпускной клапан",Bleed).gameObject.AddComponent<AudioSource>();
            air.playOnAwake=false;
            air.spatialBlend=.88f;
            air.minDistance=1.53f;
            air.maxDistance=10;
            WorkshopMix.Set(air,.44f);
            approach=AirClip(1.39f,false);
            hiss=AirClip(.59f,true);

            // A soft textured card follows each eddy. All eddies share one
            // texture and one transparent material, separate from the glass.
            mistFilm=new Material(glass){ name="Краткая взвесь" };
            owned.Add(mistFilm);
            var mask=new Texture2D(64,64,TextureFormat.RGBA32,true);
            owned.Add(mask);
            var pixels=new Color32[64*64];
            for (int y=0;y<64;y++)
            for (int x=0;x<64;x++)
            {
                float p=Mathf.PerlinNoise(x*.085f,y*.085f);
                float r=Vector2.Distance(new(x,y),new(31.5f,31.5f))/31f;
                pixels[64*y+x]=new Color(1,1,1,Mathf.Clamp01(1-r*r*1.67f)*p);
            }
            mask.SetPixels32(pixels);
            mask.Apply(true,true);
            mistFilm.SetTexture("_BaseMap",mask);
            mistFilm.SetFloat("_Cull",0);
            mistFilm.EnableKeyword("_EMISSION");
            mistFilm.SetColor("_EmissionColor",new Color(.41f,.394f,.356f));
            var quad=new Mesh {name="Пневмопочта • конденсат"};
            quad.vertices=new Vector3[]{new(-.5f,-.5f,0),new(-.5f,.5f,0),new(.5f,.5f,0),new(.5f,-.5f,0)};
            quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            quad.triangles=new[]{0,1,2,0,2,3};
            quad.RecalculateNormals();
            owned.Add(quad);
            mist=new Transform[6];
            for(int i=0;i<mist.Length;i++)
            {
                mist[i]=IntakeNode("Конденсат",Bleed);
                mist[i].localRotation=Quaternion.Euler(0,-90,59*i);
                mist[i].gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
                var r=mist[i].gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=mistFilm;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                mist[i].gameObject.SetActive(false);
            }
        }

        void TickMail()
        {
            if(ventTime<0 || Time.timeScale==0) return;
            float t=Mathf.Clamp01((Time.time-ventTime)/.562f);
            mistFilm.color=new Color(1,.99f,.98f,.8f*(1-t));
            for(int i=0;i<mist.Length;i++)
            {
                mist[i].gameObject.SetActive(t<1);
                float d=Mathf.Clamp01(t*1.36f-i*.065f);
                var travel=new Vector3(.095f+.012f*i,.016f*i-.019f,-.5f+.042f*i);
                mist[i].localPosition=Bleed+travel*d+Vector3.up*(.124f*d*d);
                mist[i].localScale=Vector3.one*(.04f+.25f*d);
            }
            if(t>=1) ventTime=-1;
        }

        // The seat only rises once the top cap can clear the fixed lintel.
        // On return the same cam motion retracts it before the basket closes.
        void PositionSeat(float tilt)
        {
            float stroke=.141f*Mathf.SmoothStep(0,1,(tilt-.72f)/.28f);
            postSeat.localPosition=mailDock.localPosition=new(-.17f,.046f+stroke,0);
            postSeat.localScale=Vector3.one;
            postPiston.localScale=new(1,.009f+stroke,1);
        }

        void PostPose(float tilt,float pressure,bool active)
        {
            cradle.localRotation=Quaternion.Euler(0,0,-39*tilt);
            PositionSeat(tilt);
            pressureArm.localRotation=Quaternion.Euler(Mathf.Lerp(-132,108,pressure),0,0);
            if (active==postLight.enabled) return;
            postLight.enabled=active;
            postLens.SetColor("_EmissionColor",postLens.color.linear*(active?3f:.04f));
        }

        internal void SeatMail(EquipmentParcel parcel)
        {
            PostPose(1,0,true);
            parcel.SetOn(mailDock);
        }

        internal IEnumerator ReceiveMail(EquipmentParcel parcel)
        {
            PostPose(0,0,false);
            air.PlayOneShot(approach);
            for(float time=0;time<1.03f;time+=Time.deltaTime)
            {
                PostPose(0,Mathf.SmoothStep(0,1,time),time>.467f);
                yield return null;
            }
            parcel.SetOn(mailDock);
            parcel.Hitbox.enabled=false;
            for(float t=0;t<1;t+=Time.deltaTime/.395f)
            {
                parcel.Root.position=mailDock.position+Vector3.up*(.81f*(1-t*t));
                yield return null;
            }
            WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.35f,mailDock.position);
            air.PlayOneShot(hiss);
            ventTime=Time.time;
            for(float t=0;t<1;t+=Time.deltaTime/.49f)
            {
                PostPose(0,1-Mathf.SmoothStep(0,1,t),true);
                float deflection=.034f*Mathf.Exp(-t*5)*Mathf.Sin(11*t);
                parcel.Root.position=mailDock.position-Vector3.up*deflection;
                // Compress only on contact, let the parcel lift off on rebound.
                float compression=Mathf.Max(0,deflection);
                postSeat.localPosition-=Vector3.up*compression;
                postSeat.localScale=new(1,1-compression/.035f,1);
                yield return null;
            }
            WorkshopAudio.Play(WorkshopSound.HingeMotion,.16f,cradle.position);
            for(float t=0;t<1;t+=Time.deltaTime/.57f)
            {
                PostPose(Mathf.SmoothStep(0,1,t),0,true);
                parcel.Root.SetPositionAndRotation(mailDock.position,mailDock.rotation);
                yield return null;
            }
            SeatMail(parcel);
        }

        internal IEnumerator MoveCarrier(Transform carrier,bool unload)
        {
            var start=mailDock.position;
            var angle=mailDock.rotation;
            var clear=start+mailDock.up*.692f;
            var shelf=intake.TransformPoint(-4.946f,1.104f,-5.765f);
            var rest=Quaternion.LookRotation(intake.right, intake.forward);
            for(float t=0;t<1;t+=Time.deltaTime/.92f)
            {
                float step=unload?t:1-t;
                float a=Mathf.SmoothStep(0,1,step/.41f);
                float b=Mathf.SmoothStep(0,1,(step-.41f)/.59f);
                var swing=Vector3.Lerp(clear,shelf,b)+intake.right*(.32f*Mathf.Sin(b*Mathf.PI));
                carrier.SetPositionAndRotation(Vector3.Lerp(start,swing,a),Quaternion.Slerp(angle,rest,b));
                yield return null;
            }
            if(unload)
            {
                carrier.SetPositionAndRotation(shelf,rest);
                WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.31f,shelf);
                yield break;
            }
            for(float t=0;t<1;t+=Time.deltaTime/.418f)
            {
                PostPose(1-Mathf.SmoothStep(0,1,t),0,true);
                carrier.SetPositionAndRotation(mailDock.position,mailDock.rotation);
                yield return null;
            }
            PostPose(0,.71f,true);
            air.PlayOneShot(hiss);
            for(float t=0;t<1;t+=Time.deltaTime/.424f)
            {
                carrier.SetPositionAndRotation(mailDock.position+Vector3.up*(.864f*t*t),mailDock.rotation);
                PostPose(0,.71f*(1-t),true);
                yield return null;
            }
            PostPose(0,0,false);
        }
    }
}
