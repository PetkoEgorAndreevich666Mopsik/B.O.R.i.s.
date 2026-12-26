#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Transform exhaustVane;
        float blowerLoad;
        AudioSource airflow;

        void BuildFanSound()
        {
            // Filtered turbulence, one seamless second. Prime the two filters
            // with the end of the same buffer to avoid a click at the splice.
            const int rate = 24000;
            var noise = new float[rate];
            var random = new System.Random(2612);
            for (int i=0;i<rate;i++) noise[i] = (float)random.NextDouble()*2-1;
            float low=0, high=0;
            for (int i=-512;i<rate;i++)
            {
                float value = noise[(i+rate)%rate];
                high += .24f*(value-high);
                low += .055f*(high-low);
                if (i>=0) noise[i] = high-low;
            }
            airflow = Child(transform,"Blower airflow",default).gameObject.AddComponent<AudioSource>();
            var clip = AudioClip.Create("Vent air",rate,1,rate,false);
            owned.Add(clip);
            clip.SetData(noise,0);
            airflow.clip = clip;
            airflow.loop = true;
            airflow.playOnAwake = false;
            airflow.panStereo = .16f;
        }

        void BuildCooling()
        {
            // Flat copper straps leave the backs of the two driver cards.
            // They pass behind the plugs and meet the processor's heat pipe.
            for (int side=-1;side<=1;side+=2)
            {
                float x = side*.2f;
                Piece(inspection,"Thermal pad",new(x,-.122f,-.286f),new(.062f,.036f,.019f),copper);
                Piece(inspection,"Driver heat strap",new(x,-.055f,-.284f),new(.033f,.143f,.013f),copper);
            }
            Piece(inspection,"Heat spreader",new(-.09f,.008f,-.288f),new(.25f,.021f,.015f),copper);
            Piece(inspection,"Fin clamp",new(.18f,.086f,-.331f),new(.012f,.102f,.009f),copper);

            // A single painted blade tip makes changes in speed easier to see
            // through the fixed guard. The outlet is beyond the shoulder loom.
            Piece(fan,"Rotor index",new(.04f,.02f,-.004f),new(.011f,.019f,.002f),cream)
                .localRotation = Quaternion.Euler(0,0,33);
            Piece(inspection,"Exhaust duct",new(.397f,.097f,-.354f),new(.052f,.105f,.011f),rubber);
            for (int i=0;i<5;i++)
                Piece(inspection,"Exhaust slat",new(.397f,.055f+i*.021f,-.363f),new(.049f,.006f,.009f),steel);
            exhaustVane = Child(inspection,"Exhaust vane",new(.382f,.124f,-.379f));
            Disc(inspection,"Vane pin",new(.382f,.124f,-.383f),.016f,.005f,brass);
            Piece(exhaustVane,"Airflow tab",new(0,-.029f,0),new(.014f,.056f,.004f),cream);
            Piece(exhaustVane,"Tab stripe",new(0,-.048f,-.003f),new(.014f,.008f,.003f),enamel);
        }

        void ShowCooling(bool powered,bool running)
        {
            // The bench cuts the fan immediately. While powered, extra airflow
            // rises with drive activity and settles more slowly after a stroke.
            if (!powered)
            {
                if (airflow.isPlaying) airflow.Stop();
                blowerLoad = 0;
                exhaustVane.localRotation = Quaternion.identity;
                return;
            }
            blowerLoad = Mathf.MoveTowards(blowerLoad,running ? 1 : 0,Time.deltaTime*(running ? 3 : .8f));
            airflow.pitch = Mathf.Lerp(.68f,1.04f,blowerLoad);
            WorkshopMix.Set(airflow,Mathf.Lerp(.018f,.073f,blowerLoad)*
                (inspection.gameObject.activeSelf ? 1 : .38f),WorkshopMix.Channel.Ambience);
            if (!airflow.isPlaying) airflow.Play();
            fan.Rotate(0,0,-Mathf.Lerp(260,590,blowerLoad)*Time.deltaTime);
            float flutter = Mathf.Sin(fan.localEulerAngles.z*Mathf.Deg2Rad*2);
            exhaustVane.localRotation = Quaternion.Euler(0,0,14+50*blowerLoad+3*flutter);
        }
    }
}
#endif
