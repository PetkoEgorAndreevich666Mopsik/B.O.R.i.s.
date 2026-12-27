using UnityEngine;
using static System.Math;

namespace BORis
{
    // Match the C-07 sky clock. Local dates at 52 N, 2 E, UTC+1. +Z is the
    // glazing normal, 282 degrees clockwise from north. +X points to the pier.
    internal readonly struct CoastSky
    {
        const double Rad = PI/180;
        public readonly Vector3 Sun, Moon;
        public readonly float LunarDay, Illumination, Day, Night, Sidereal;
        public const float Lunation = 29.53059f;

        static double S(double a) => Sin(a*Rad);
        static double C(double a) => Cos(a*Rad);

        static readonly double Epoch=(new System.DateTime(2019,3,21)-new System.DateTime(2000,1,1,12,0,0)).TotalDays;

        public CoastSky(int day, float hour)
        {
            // Simulation origin is the spring equinox used in the design studies.
            double t=Epoch+(day-1)+(hour-1)/24.0;
            double g=357.529+.98560028*t;
            double lon=280.459+.98564736*t+1.915*S(g)+.02*S(2*g);
            double tilt=23.439-.00000036*t;
            double st=280.46061837+360.98564736629*t+2;
            Sidereal=(float)((st%360)*Rad);
            Vector3 Project(double l, double b, bool moon)
            {
                double x=C(b)*C(l), y=C(tilt)*C(b)*S(l)-S(tilt)*S(b);
                double z=S(tilt)*C(b)*S(l)+C(tilt)*S(b);
                double h=st*Rad-Atan2(y,x), r=Sqrt(Max(0,1-z*z));
                double east=-r*Sin(h), north=z*C(52)-r*Cos(h)*S(52);
                double up=z*S(52)+r*Cos(h)*C(52);
                double az=Atan2(east,north)-282*Rad;
                double alt=Asin(Max(-1,Min(up,1)));
                if (moon) alt-=.95*Rad*Cos(alt);
                return new Vector3((float)(Cos(alt)*Sin(az)),(float)Sin(alt),(float)(Cos(alt)*Cos(az)));
            }

            Sun=Project(lon,0,false);
            double m=134.963+13.064993*t, f=93.272+13.229350*t, d=297.850+12.190749*t;
            double lm=218.316+13.176396*t+6.289*S(m)+1.274*S(2*d-m)+.658*S(2*d)+.214*S(2*m)
                     -.186*S(g)-.114*S(2*f)+.059*S(2*d-2*m)+.057*S(2*d-g-m)+.053*S(2*d+m)
                     +.046*S(2*d-g)+.041*S(g-m)-.035*S(d)-.031*S(g+m);
            double bm=5.128*S(f)+.28*S(m+f)+.277*S(m-f)+.173*S(2*d-f)+.055*S(2*d+f-m)
                     +.046*S(2*d-f-m)+.033*S(2*d+f)+.017*S(2*m+f);
            Moon=Project(lm,bm,true);
            double cycle=(lm-lon)/360;
            LunarDay=(float)(cycle-Floor(cycle))*Lunation;
            Illumination=(float)(.5-.5*C(bm)*C(lm-lon));
            Day=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.048f,.42f,Sun.y));
            Night=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.016f,-.197f,Sun.y));
        }
    }
}
