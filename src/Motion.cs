using System;

namespace Luma {
    internal sealed class Motion {
        // Linear time is kept separate from the shape of the reveal. A change of
        // direction brakes the existing motion before starting the return journey.
        double velocity;
        public void Reset(){velocity=0;}
        public double Step(double phase,bool open,double dt,int duration) {
            if(dt<=0)return phase;
            double target=open?1:-1;
            if(phase<=0||phase>=1)velocity=target;
            double remaining=dt;
            while(remaining>0) {
                double slice=Math.Min(remaining,4);
                double before=velocity;
                velocity+=Math.Sign(target-velocity)*Math.Min(Math.Abs(target-velocity),slice/36);
                phase+=(before+velocity)*.5*slice/duration;
                remaining-=slice;
                if(phase<=0||phase>=1) {
                    phase=Math.Max(0,Math.Min(1,phase));
                    velocity=0;
                    if(open==(phase==1))break;
                    velocity=target;
                }
            }
            return phase;
        }
        public static double Smooth(double t) {
            if(t<=0)return 0;if(t>=1)return 1;
            return t*t*(3-2*t);
        }
        // A short acceleration and a longer, low-velocity settling phase.
        public static double Spread(double phase) {
            return Smooth(phase+.32*phase*(1-phase));
        }
        public static double Depth(double phase) {
            return Smooth(phase+.48*phase*(1-phase));
        }
        // The glass reveals a stationary row. Icons never travel laterally or
        // bunch up while the available width is still small.
        public static double Visibility(double phase,double fraction) {
            double start=.20+.40*fraction;
            return Smooth((phase-start)/(.42-.03*fraction));
        }
        public static double FilterFrame(double ms,double previous) {
            if(ms<=0)return 0;
            // Keep an occasional late presentation from moving the rim twice
            // the usual distance. Adapt to real refresh changes within a few frames.
            if(previous<=0)return Math.Min(ms,18);
            double bounded=Math.Max(previous*.55,Math.Min(previous*1.4,ms));
            return Math.Min(32,previous+.55*(bounded-previous));
        }
    }
}
