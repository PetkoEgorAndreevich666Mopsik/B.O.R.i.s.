using UnityEngine;

namespace BORis
{
    internal sealed partial class MasterGlove
    {
        public const float SleeveLength = 1.26f;

        Cut Arm(bool articulated = false)
        {
            const int skin = 0, twill = 1, hem = 2;
            var cut = new Cut(right,articulated);
            // The ulna projects through one side at the wrist, opposite
            // the paired flexors. Feather the skin inside the leather binding.
            static Vector3 Flexors(int row, float theta, Vector3 p)
            {
                float line = theta + p.z*.0045f;
                float muscle = Bell((p.z+62)/41);
                float ridge = .033f*Mathf.Cos(3*line+.7f)
                    + .027f*Mathf.Sin(5*line) + .018f*Mathf.Cos(7*line-.8f);
                p.x = p.x*(1+ridge*muscle) + 2.6f*muscle;
                p.y = p.y*(1+ridge*muscle) + 1.3f*Bell((p.x+8)/4)*Bell((p.z+28)/18);
                return p;
            }
            cut.Loft(skin,40,new Ring[]
            {
                new(-128,46,44,.46f),new(-104,44,40,.54f),
                new(-89,43,37,.67f),new(-82,42,36,.77f),new(-76,41,35,.91f),
                new(-65,39,33),new(-49,36,30),new(-33,34,27),
                new(-24,34,26,.99f),new(-17,34,25,.94f),new(-11,33,24,.80f),
                new(-4,31,23,.65f),new(1,29,21,.57f),new(6,23,17,.46f),new(10,14,10,.39f)
            },.90f,warp:Flexors);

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
                float valley = (p.z + 201 + 16*Mathf.Sin(theta + .5f) - 8*side) / 11;
                roll += (.062f*Bell(valley+.94f) - .11f*Bell(valley))
                    * (.51f+.49f*Mathf.Cos(theta-.78f));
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
                new(-220,66,62),new(-213,65,63),new(-206,66,64),new(-200,67,65),
                new(-192,68,65),new(-185,67,64),new(-178,66,63),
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
            // Doubled cloth tab tucked back over the cuff, caught by a snap.
            cut.Loft(hem,22,new Ring[]
            {
                new(-157,14,2.7f,.76f,40,44),new(-147,14,3.2f,.93f,43,47),
                new(-135,14,3.2f,1,45,50),new(-126,14,3.2f,1,44,50),
                new(-117,14,3.2f,.94f,41,48),new(-106,14,3f,1,38,46),
                new(-98,12,2.8f,1,36,44),new(-93,8,2.8f,.89f,35,43),
                new(-92,4,2f,.73f,34,42)
            },.58f,new Vector3(.77f,-.64f,0));
            Stud(cut,new(39,48,-103),new(.62f,.76f,.3f),6.5f);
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
            if (articulated)
            {
                // Append after the shared pattern so the AO indices at the
                // rolled cuff still match. Continue the upper sleeve past the
                // lower clipping edge of the overhead lens at any working depth.
                cut.Loft(twill,40,new Ring[] {
                    new(-1000*SleeveLength,86,80),new(-892,93,89),new(-713,104,97),
                    new(-646,99,92),new(-612,92,85),new(-590,82,79),
                    new(-568,78,75,.93f),new(-554,80,76),new(-529,79,75),
                    new(-502,76,74),new(-483,72,70,.9f),new(-468,73,71),
                    new(-457,72,70),new(-447,67,66),new(-438,62,62,.8f)
                },warp:Folds);
            }
            return cut;
        }
    }
}
