using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.UltimateRoutes
{
    // One actor can sustain just one native cast. Reserve independent invisible
    // casters before the pull for concurrent circles, rays and remembered AOEs.
    internal sealed class RouteEffects
    {
        private readonly Dictionary<Beat,int[]> _indices=new Dictionary<Beat,int[]>();
        internal readonly SimActor[] Helpers;

        private readonly Dictionary<Beat,Vector2> _offscreen=new Dictionary<Beat,Vector2>();
        internal RouteEffects(Stage stage)
        {
            var freeAt=new List<double>();
            foreach(var b in stage.Beats.Where(b=>b.Action!=0).OrderBy(b=>b.At-b.Cast))
            {
                if(stage.Actors[b.Source].Helper)continue;
                if(!b.DrawTrails && !b.Impact.HasValue)
                {
                    // Transition attacks may resolve after a model has left.
                    // Keep their native effects separate from the hidden model.
                    var last=stage.Moves.Where(m=>m.Index==b.Source && m.Time<=b.At-b.Cast+.00001)
                        .OrderBy(m=>m.Time).LastOrDefault()??stage.Actors[b.Source];
                    if(last.Visible)continue;
                    _offscreen.Add(b,last.Pos);
                }
                int count=b.DrawTrails?b.Trails.Count:1;
                var group=_indices[b]=new int[count];
                for(int i=0;i<count;i++)
                {
                    var index=freeAt.FindIndex(t=>t<=b.At-b.Cast);
                    if(index<0){ index=freeAt.Count; freeAt.Add(0); }
                    group[i]=index;
                    // Ordained ground previews persist until the later detonation.
                    freeAt[index]=b.At+(b.Action==18575 ? 8 : .65);
                }
            }
            Helpers=new SimActor[freeAt.Count];
        }

        internal bool Has(Beat b) => _indices.ContainsKey(b);
        internal bool Offscreen(Beat b) => _offscreen.ContainsKey(b);
        internal void ForEach(Beat b,Vector2[] positions,float heading,Action<SimActor,Vector2,float> action)
        {
            int[] group=_indices[b];
            for(int i=0;i<group.Length;i++)
            {
                var helper=Helpers[group[i]];
                var at=b.DrawTrails?positions[i]:b.Impact??_offscreen[b];
                float direction=b.Direction??heading;
                if(Vector2.DistanceSquared(helper.Pos,at)>.0001 || Math.Abs(helper.Heading-direction)>.0001)
                {
                    helper.Pos=at;
                    helper.Heading=direction;
                    helper.ActorSetPos(new Vector3(at,0),direction);
                }
                action(helper,at,direction);
            }
        }
    }
}
