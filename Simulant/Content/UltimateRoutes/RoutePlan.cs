using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.UltimateRoutes
{
    // Independent of the renderer. Coordinates are world-space X/Y (east/south).
    internal static class Layout
    {
        internal static readonly Vector2 C = new Vector2(100, 100);
        internal static Vector2 P(double east, double south) => C + new Vector2((float)east, (float)south);
        internal static Vector2 R(double clockwiseDegreesFromNorth, double radius)
        {
            double a = clockwiseDegreesFromNorth * Math.PI / 180;
            return P(Math.Sin(a)*radius, -Math.Cos(a)*radius);
        }
        internal static Vector2[] Slots(Func<int, Vector2> fn) => Enumerable.Range(0,8).Select(fn).ToArray();
        internal static Vector2[] All(Vector2 spot) => Slots(i => spot);
        internal static int[] Shuffle(Random rng, params int[] slots)
        {
            int[] list = slots.Length == 0 ? Enumerable.Range(0,8).ToArray() : slots.ToArray();
            for (int i = list.Length - 1; i > 0; --i)
            {
                int j = rng.Next(i+1), tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
            return list;
        }
        internal static readonly string[] Roles = { "MT","ST","H1","H2","D1","D2","D3","D4" };
        internal static string Role(int index) => Roles[index];
        internal static float Heading(Vector2 v) => (float)Math.Atan2(v.X,v.Y);
        internal static Vector2 Unit(Vector2 v) => v.LengthSquared() < 1e-6f ? Vector2.UnitY : Vector2.Normalize(v);
        internal static string Bearing(Vector2 v)
        {
            if (v.Length() < .65) return "场心";
            string[] dirs = {"北","东北","东","东南","南","西南","西","西北"};
            double degrees=(Math.Atan2(v.X,-v.Y)*180/Math.PI+360)%360;
            int d=(int)Math.Round(degrees/45);
            string angle=Math.Abs(degrees-d*45)*Math.PI/180*v.Length()>.8
                ? "("+degrees.ToString("0")+"°)" : "";
            return dirs[d%8]+angle+" "+v.Length().ToString("0.#")+"m";
        }
    }

    internal sealed class Stage
    {
        internal readonly int Phase;
        internal readonly string Title;
        internal readonly double Duration;
        internal int Legacy;
        internal Vector2[] Start;
        internal sealed class ActorPose
        {
            internal int Index;
            internal double Time;
            internal Vector2 Pos;
            internal bool Visible;
            internal float Heading;
            internal uint BaseId, NameId;
            internal bool Helper => BaseId==6358 || BaseId==9020;
        }
        internal readonly List<ActorPose> Actors = new List<ActorPose>();
        internal readonly List<ActorPose> Moves = new List<ActorPose>();
        internal readonly List<Beat> Beats = new List<Beat>();
        internal Stage(int phase, string title, double duration)
        {
            Phase=phase; Title=title; Duration=duration;
        }
        internal int Actor(uint baseId, uint nameId, Vector2 pos, bool visible=true, double facing=180)
        {
            int index=Actors.Count;
            Actors.Add(new ActorPose { Index=index, BaseId=baseId, NameId=nameId, Pos=pos,
                Visible=visible, Heading=(float)((180-facing)*Math.PI/180) });
            return index;
        }
        internal void Place(double at, int actor, Vector2 pos, double facing=180, bool visible=true)
            => Moves.Add(new ActorPose { Index=actor, Time=at, Pos=pos, Visible=visible,
                Heading=(float)((180-facing)*Math.PI/180) });
        internal void Hide(double at, int actor) => Place(at,actor,Actors[actor].Pos,visible:false);

        internal Beat Hit(double at,string name,uint action, Vector2[] spots=null,string hint="",
            double lead=5,double tolerance=3,int target=-1,int source=0,double cast=0)
        {
            if (at<0 || at>Duration || lead<0 || cast<0 || target < -1 || target>=8 ||
                (spots!=null && spots.Length!=8))
                throw new ArgumentException(Title + " 时间或分组错误 " + name + " @" + at);
            var b = new Beat { At=at, Name=name, Action=action, Spots=spots?.ToArray(),
                Hint=hint, Lead=lead, Tolerance=tolerance, Target=target, Source=source, Cast=cast };
            Beats.Add(b);
            return b;
        }
    }

    internal sealed class Beat
    {
        internal double At, Lead, Tolerance, Cast;
        internal uint Action;
        internal int Source, Target;
        internal string Name, Hint, BlindCue;
        internal Vector2[] Spots;
        internal Vector2? Impact, PushOrigin;
        internal float? Direction;
        internal bool IgnoreImmunity, SkipEffect, DrawTrails;
        internal float Push;
        internal bool? Moving;
        internal readonly Dictionary<int,string> Prompts = new Dictionary<int,string>();
        internal readonly Dictionary<int,string> BlindPrompts = new Dictionary<int,string>();
        internal readonly Dictionary<int,uint> Icons = new Dictionary<int,uint>();
        // Nonnegative indices are party slots. A negative value is -actorIndex-1.
        internal readonly List<(int From,int To,uint Id)> Links = new List<(int,int,uint)>();
        internal readonly Dictionary<int,(Vector2 Aim, bool Away)> Facing =
            new Dictionary<int,(Vector2,bool)>();
        internal readonly List<(int Slot,double Delay,float Radius)> Trails = new List<(int,double,float)>();
        private readonly List<(string Label, Func<Vector2[],int,bool> Safe)> _rules =
            new List<(string,Func<Vector2[],int,bool>)>();
        internal bool Scored => Spots!=null && Tolerance>0 || _rules.Count>0 ||
            Trails.Count>0 || Facing.Count>0 || Moving.HasValue;

        // 一部分点名仅有文字表现。盲练保留点名，省略解法和落点。
        internal Beat Cue(string text) { BlindCue=text; return this; }
        internal Beat Tell(int slot,string text) => Guide(slot,text,text);
        internal Beat Guide(int slot,string text,string cue=null)
        {
            Prompts[slot]=Prompts.TryGetValue(slot,out string prev) ? prev + "，" + text : text;
            if(!string.IsNullOrEmpty(cue))
                BlindPrompts[slot]=BlindPrompts.TryGetValue(slot,out var prior) ? prior+"，"+cue : cue;
            return this;
        }
        internal Beat Mark(int slot,uint icon) { Icons[slot]=icon; return this; }
        internal Beat Link(int fromSlot,int targetSlot,uint id)
        {
            Links.Add((fromSlot,targetSlot,id));
            return this;
        }
        internal Beat Ground(Vector2 pos) { Impact=pos; return this; }
        internal Beat Aim(Vector2 from,Vector2 to) { Direction=Layout.Heading(to-from); return this; }
        internal Beat CastOnly() { SkipEffect=true; return this; }
        // A stored position may belong to a previous mechanic. Only emit an
        // effect at that position when this action really is the puddle.
        internal Beat Puddles() { DrawTrails=true; return this; }
        internal Beat Face(int slot,Vector2 point,bool away=false) { Facing[slot]=(point,away); return this; }
        internal Beat Trail(int slot,double delay,double radius)
        {
            Trails.Add((slot,delay,(float)radius));
            return this;
        }
        internal Beat Motion(bool move) { Moving=move; return this; }
        internal Beat Knock(Vector2 center,double distance,bool ignoreImmunity=true)
        {
            PushOrigin=center; Push=(float)distance; IgnoreImmunity=ignoreImmunity;
            return this;
        }
        internal Vector2 Landing(Vector2 from) => PushOrigin.HasValue
            ? from+Push*Layout.Unit(from-PushOrigin.Value) : from;
        private Beat Rule(string label, Func<Vector2[],int,bool> safe)
        {
            _rules.Add((label,safe));
            return this;
        }
        internal Beat Check(Func<Vector2[],int,bool> safe) => Rule("分工未满足",safe);
        internal Beat Circle(Vector2 center,double radius)
            => Rule("踩中圆形范围",(p,i) => Vector2.Distance(p[i],center)>radius);
        internal Beat Donut(Vector2 center,double inner,double outer=60)
            => Rule("踩中环形范围",(p,i) => {
                var d=Vector2.Distance(p[i],center);
                return d<inner || d>outer;
            });
        internal Beat Line(Vector2 from,Vector2 to,double halfWidth)
        {
            Vector2 axis=Layout.Unit(to-from);
            float length=Vector2.Distance(from,to);
            return Rule("踩中直线",(p,i) => {
                var d=p[i]-from;
                float projection=Vector2.Dot(d,axis);
                return projection<0 || projection>length || Math.Abs(d.X*axis.Y-d.Y*axis.X)>halfWidth;
            });
        }
        internal Beat Cone(Vector2 from,Vector2 aim,double range,double fullDegrees)
        {
            Vector2 axis=Layout.Unit(aim-from);
            double edge=Math.Cos(fullDegrees*Math.PI/360);
            return Rule("踩中扇形范围",(p,i) => {
                Vector2 d=p[i]-from;
                return d.Length()>range || Vector2.Dot(d,axis)<edge*d.Length();
            });
        }
        internal Beat Spread(double minDistance,params int[] marked)
        {
            var indices=marked.Length==0 ? Enumerable.Range(0,8).ToArray() : marked.ToArray();
            return Rule("分散重叠",(p,i) => {
                for(int j=0;j<8;j++)
                    if(i!=j && (Array.IndexOf(indices,i)>=0 || Array.IndexOf(indices,j)>=0) &&
                       Vector2.Distance(p[i],p[j])<minDistance)return false;
                return true;
            });
        }
        internal Beat Stack(int slot,double radius,int count)
            => Occupants(slot,default(Vector2),radius,count,"分摊");
        internal Beat Tower(Vector2 center,double radius,int count)
            => Occupants(-1,center,radius,count,"踩塔");
        private Beat Occupants(int slot,Vector2 center,double radius,int count,string label)
        {
            return Rule(label+"人数应为 "+count,(p,i) => {
                var at=slot<0 ? center : p[slot];
                if(p.Count(x=>Vector2.Distance(x,at)<=radius)==count)return true;
                var expected=Spots!=null && Vector2.Distance(Spots[i],slot<0?center:Spots[slot])<=radius;
                return !expected && Vector2.Distance(p[i],at)>radius && (slot>=0 || Spots!=null);
            });
        }

        // One value per mechanic, sampled from the same eight positions on the resolution frame.
        internal string Failure(Vector2[] p,int i,Vector2[] trailCenters=null,
            float? heading=null, bool? moved=null)
        {
            if(trailCenters!=null)
                for(int j=0;j<Trails.Count;j++)
                    if(Vector2.Distance(p[i],trailCenters[j])<=Trails[j].Radius)return "未避开先前落点";
            if(heading.HasValue && Facing.TryGetValue(i,out var rule))
            {
                var forward = new Vector2((float)Math.Sin(heading.Value),(float)Math.Cos(heading.Value));
                var offset = rule.Aim-p[i];
                if(offset.LengthSquared()>.001f && Vector2.Dot(forward,Vector2.Normalize(offset))*
                    (rule.Away?-1:1)<.7071f)return rule.Away?"需要背对":"需要面向";
            }
            if(moved.HasValue && Moving.HasValue && moved.Value!=Moving.Value)
                return Moving.Value?"结算时需要移动":"结算时需要停步";
            foreach(var r in _rules)
                if(!r.Safe(p,i))return r.Label;
            if(Spots!=null && Tolerance>0 && Vector2.Distance(p[i],Spots[i])>Tolerance)
                return "偏离分工点 "+Vector2.Distance(p[i],Spots[i]).ToString("0.0")+"m";
            return null;
        }
    }
}
