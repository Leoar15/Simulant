using System;
using System.Collections.Generic;
using System.Numerics;

namespace Simulant.Content.M12s
{
    // Absolute seconds from pull in every chapter, positions are absolute ACT XY (north = smaller Y).
    // Party MT ST H1 H2 D1 D2 D3 D4. Actor -1 boss, 0..7 and 34..41 clones, 8..23 casters, 24..33 spheres.
    internal sealed partial class M12Plan
    {
        // 结算范围只用于显示本次命中，独立于读条、点名和场地预兆。
        private const double ImpactSeconds = .55;
        internal static readonly Vector2 Center = new Vector2(100,100);
        internal static readonly string[] Roles = { "MT","ST","H1","H2","D1","D2","D3","D4" };
        internal readonly Random Rng;
        internal readonly int Self;
        internal bool LateStart { get; set; }
        internal readonly List<M12Node> Nodes = new List<M12Node>();
        internal M12Plan(Random rng, int self)
        {
            if (self<0 || self>=8) throw new ArgumentOutOfRangeException(nameof(self));
            Rng=rng ?? throw new ArgumentNullException(nameof(rng));
            Self=self;
        }
        internal static Vector2 P(float dx, float dy) => Center + new Vector2(dx,dy);
        internal static float Face(Vector2 from, Vector2 to) => (float)Math.Atan2(to.X-from.X,to.Y-from.Y);
        internal void At(double time,string label,Action<M12View> run) => Nodes.Add(new M12Node(time,label,run));
        // Give one target per role. Bots start walking at start and get there by hit-.20. Player is NEVER moved.
        // By default grade the player's assigned point only. Set radius=0 for movement without a check (use At for custom checks).
        internal void Step(double start,double hit,string label,Vector2[] points,float radius=2.6f,string hint=null,double hold=0,string cue=null)
        {
            if (points==null || points.Length!=8 || start>=hit || radius<0)
                throw new ArgumentException("无效走位节点 " + label);
            var targets = (Vector2[])points.Clone();
            var goal = targets[Self];
            At(start,label+"·走位",v =>
            {
                for (int slot=0;slot<8;slot++)
                    if (slot!=Self) v.Move(slot,targets[slot],Math.Max(start+.01,hit-.20),Math.Max(hit+.06,hold));
                v.Guide(goal,Math.Max(1.25f,Math.Min(radius,2f)),hit-start);
                if (!string.IsNullOrWhiteSpace(hint)) v.Hint(hint,cue);
            });
            if (radius>0)
                At(hit,label,v =>
                {
                    if (Vector2.DistanceSquared(v.Pos[Self],goal) > radius*radius+.0001f)
                        v.Fail(label+"，偏离分配位置。");
                });
        }
        // 主时间轴给出到技能结算的秒数，SimActor 读条结束后另等 0.3 秒再播结算。
        internal void BossCast(double start,double seconds,uint action,string label,float heading=0)
            => At(start,label,v=>v.Cast(-1,action,(float)(seconds-.3),v.BossPosition,heading));
        internal void Tell(double at,string message) => At(at,message,v=>v.Hint(message));
    }
    internal sealed class M12Node
    {
        internal readonly double Time;
        internal readonly string Label;
        internal readonly Action<M12View> Run;
        internal M12Node(double time,string label,Action<M12View> run){Time=time; Label=label; Run=run;}
    }
    // In At callbacks use v.Pos[slot] for live snapshot, v.Fail if the player failed. All views refetch actor poses.
    internal abstract class M12View
    {
        internal abstract Vector2[] Pos {get;}
        internal virtual Vector2 BossPosition => M12Plan.Center;
        internal virtual float Heading(int slot) => 0;
        internal virtual void Turn(int slot,float heading) { }
        internal virtual void Cone(Vector2 from,float heading,float degrees,float radius,double seconds) { }
        internal virtual void Tower(int index,uint objectId,Vector2 point) { }
        internal virtual void ClearTowers() { }
        internal virtual void Warp(int slot,Vector2 point) { }
        internal virtual void Guide(Vector2 point,float radius,double seconds) => Ring(point,radius,seconds,true);
        internal abstract void Fail(string reason);
        internal abstract void Say(string message);
        internal virtual void Hint(string instruction,string cue=null) => Say(instruction);
        internal abstract void Place(int actor, Vector2 point, float heading=0);
        internal abstract void Hide(int actor);
        internal abstract void Cast(int actor,uint action,float seconds,Vector2 point,float heading=0);
        internal abstract void Hit(int actor,uint action,Vector2 point,float heading=0);
        internal abstract void Ring(Vector2 point,float radius,double seconds,bool safe=false);
        internal abstract void Line(Vector2 from,float heading,float length,float width,double seconds);
        internal abstract void Icon(int slot,uint id);
        internal abstract void Status(int slot,ushort id,float duration,ushort stacks=0);
        internal abstract void Tether(int actor,int slot,uint id);
        internal abstract void Untether(int actor,uint id);
        internal abstract void Move(int slot,Vector2 point,double arrive,double hold);
        internal abstract void Map(uint index,ushort state,ushort previous);
    }
}
