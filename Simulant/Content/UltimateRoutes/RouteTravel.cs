using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.UltimateRoutes
{
    // Compute motion separately from the timeline. Positions on all simultaneous
    // hits must be read before a knockback or the start of the next movement.
    internal sealed class RouteTravel
    {
        internal sealed class Leg
        {
            internal int Slot;
            internal Vector2 From, To;
            internal double Start, End, Deadline;
            internal byte Speed;
            internal bool Push;
        }

        internal readonly List<Leg> Legs=new List<Leg>();
        internal readonly Vector2[] Opening;
        internal RouteTravel(Stage s,Vector2 center)
        {
            var groups = s.Beats.GroupBy(b=>b.At).OrderBy(g=>g.Key);
            Opening = s.Start ?? s.Beats.OrderBy(b=>b.At).FirstOrDefault(b=>b.Spots!=null)?.Spots ??
                Layout.All(center);
            var last=(Vector2[])Opening.Clone();
            double free=0;
            foreach(var group in groups)
            {
                Beat step=group.FirstOrDefault(b=>b.Spots!=null);
                if(step!=null)
                {
                    for(int i=0;i<8;i++)
                    {
                        Vector2 to=step.Spots[i];
                        double d=Vector2.Distance(last[i],to);
                        if(d < .01)continue;
                        // Ordinary run speed whenever possible. Leave time for network
                        // movement smoothing and never depart before the preceding hit.
                        double start=Math.Max(free,step.At-d/6-.24);
                        double span=Math.Max(.01,step.At-start);
                        double speed=Math.Max(6,d/Math.Max(.01,span-Math.Min(.20,span*.10)));
                        byte param=(byte)Math.Min(78,Math.Ceiling(speed*10));
                        Legs.Add(new Leg { Slot=i, From=last[i], To=to, Start=start,
                            End=start+d*10/param, Deadline=step.At, Speed=param });
                        last[i]=to;
                    }
                    free=step.At+.04;
                }
                foreach(var b in group.Where(b=>b.PushOrigin.HasValue))
                {
                    for(int i=0;i<8;i++)
                    {
                        var to=b.Landing(last[i]);
                        Legs.Add(new Leg{Slot=i,From=last[i],To=to,Start=b.At,End=b.At+.50,
                            Deadline=b.At+.50,Push=true});
                        last[i]=to;
                    }
                    free=b.At+.60;
                }
            }
            // During an ordained move the solution can be the very same spot
            // before and after. Demonstrate a short out-and-back inside it.
            var gestures=new List<Leg>();
            foreach(var b in s.Beats.Where(x=>x.Moving==true))
            {
                for(int i=0;i<8;i++)
                {
                    if(Legs.Any(l=>l.Slot==i && l.Start<b.At && l.End>b.At-.45))continue;
                    var pos=At(i,b.At);
                    var half=pos+Layout.Unit(center-pos)*.65f;
                    gestures.Add(new Leg{Slot=i,From=pos,To=half,Start=b.At-.39,End=b.At-.39+.65/4,
                        Deadline=b.At-.2,Speed=40});
                    gestures.Add(new Leg{Slot=i,From=half,To=pos,Start=b.At-.19,End=b.At-.19+.65/5,
                        Deadline=b.At,Speed=50});
                }
            }
            Legs.AddRange(gestures);
            Legs.Sort((a,b)=>a.Start.CompareTo(b.Start));
        }

        internal Vector2 At(int slot,double time)
        {
            Vector2 pos=Opening[slot];
            foreach(var leg in Legs)
            {
                if(leg.Slot!=slot || time<=leg.Start)continue;
                pos=time>=leg.End ? leg.To :
                    Vector2.Lerp(leg.From,leg.To,(float)((time-leg.Start)/(leg.End-leg.Start)));
            }
            return pos;
        }
    }
}
