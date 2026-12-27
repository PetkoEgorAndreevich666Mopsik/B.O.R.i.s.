using UnityEngine;

namespace BORis
{
    internal sealed partial class MasterGlove
    {
        Cut Arm()
        {
            const int skin = 0, twill = 1, hem = 2;
            var cut = new Cut(right);
            cut.Loft(skin,32,new Ring[]
            {
                new(-128,46,44,.54f), new(-101,44,40,.66f),
                new(-84,42,37,.83f), new(-68,40,35),new(-41,37,31),
                new(-21,36,29,.98f),new(-9,36,28,.87f),
                new(-1,35.5f,28,.70f),new(11,31,23,.56f),new(22,19,14,.46f)
            },.94f);

            // Bias the folds around the elbow, then carry a finer diagonal
            // crease into the rolled cuff where the material bunches up.
            static Vector3 Folds(int i, float theta, Vector3 p)
            {
                float elbow = Mathf.Exp(-Mathf.Pow((p.z+297)/95,2));
                float angle = theta + p.z*.0055f;
                float side = Mathf.Sin(2*angle+.5f);
                float cuff = Mathf.InverseLerp(-130,-195,p.z);
                float roll = 1 + .024f*side + .033f*Mathf.Sin(5*angle) +
                    (.012f + .02f*elbow)*Mathf.Cos(8*theta + p.z*.013f);
                p.x *= roll;
                p.y = roll*p.y + 4*elbow;
                p.z += cuff*(11*side+8*Mathf.Cos(theta)) +
                    6*Mathf.Sin(angle)*Mathf.Cos(p.z*.034f);
                return p;
            }
            cut.Loft(twill,40,new Ring[]
            {
                new(-475,66,66,.8f),new(-437,68,67),new(-384,69,67),
                new(-349,72,69),new(-333,70,66,.94f),new(-325,65,63,.82f),
                new(-315,71,68),new(-306,74,70),new(-295,72,69),
                new(-286,65,63,.79f),new(-278,65,62,.81f),new(-269,71,68),
                new(-258,72,68),new(-247,68,65),new(-230,64,62,.95f),
                new(-213,65,63),new(-192,68,65),new(-178,66,63),
                new(-168,60,58,.81f),new(-161,60,59,.91f),
                new(-151,64,62),new(-140,65,63),new(-130,62,59,.79f),
                new(-119,56,52,.62f),new(-106,46,43,.58f)
            },panel:(i,j) => j==1 || j==2 ? hem : twill, warp:Folds);
            static Vector3 Roll(int i, float theta, Vector3 p)
            {
                float r = 1+.019f*Mathf.Sin(4*theta+.8f) + .012f*Mathf.Cos(7*theta+p.z*.02f);
                p.x *= r;
                p.y *= r;
                p.z += 3.4f*Mathf.Cos(theta) - 2.3f*Mathf.Sin(2*theta-.8f);
                return p;
            }
            cut.Loft(twill,48,new Ring[]
            {
                new(-138,56,54,.58f),new(-135,65,63,.68f),
                new(-131,68,65,.95f),new(-126,68,65),new(-121,64,62,.91f),
                new(-118,62,60,.79f),new(-115,64,62),new(-108,62,60),
                new(-96,58,56),new(-91,57,54),new(-88,55,52,.86f),
                new(-86,56,53),new(-83,55,52),new(-81,51,49,.93f),
                new(-82,46,44,.75f),new(-84,42,39,.5f)
            },.95f,panel:(i,j) => i is 0 or 4 or 5 or 10 or 13 or 14 || j < 2 ? hem : twill,warp:Roll);
            Stud(cut,new(37,44,-103),new(.62f,.76f,.3f),6.7f);
            static Vector3 Edge(float a)
            {
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                return Roll(0,a,new Vector3(
                    57.8f*Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.95f),
                    55.1f*Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),.95f),-93));
            }
            for (int i = 0; i < 46; ++i)
            {
                float a = i * (Mathf.PI/23);
                cut.Seam(Thread,.55f,Vector3.forward,Edge(a),Edge(a+.046f),Edge(a+.091f));
            }
            return cut;
        }
    }
}
