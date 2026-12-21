using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Forma.Editor
{
    // Snapshots, cache entries and outputs contain only managed values.
    internal sealed class ModifierEvaluation : IDisposable
    {
        const int Version=1;
        internal sealed class Output
        {
            internal readonly Modifier Node;
            internal readonly Vector2[] Points;
            internal readonly float Depth;
            internal readonly Output Input;
            internal readonly int Hash,Evaluator=Version;
            internal Output(Modifier n,Vector2[] points,float depth,Output input=null,int hash=0)
            { Node=n; Points=points; Depth=depth; Input=input; Hash=hash; }
        }
        internal sealed class Result
        {
            internal readonly object Ticket;
            internal Result(object ticket=null) { Ticket=ticket; }
            internal readonly Dictionary<string,Output> Values=new Dictionary<string,Output>();
            internal readonly List<string> Changed=new List<string>();
        }
        internal sealed class Job : IDisposable
        {
            internal readonly long Generation;
            internal readonly int Revision,ProfileRevision;
            internal readonly Modifier[] Nodes;
            internal readonly Vector2[] Points;
            internal readonly float Depth;
            readonly CancellationTokenSource cancel=new CancellationTokenSource();
            internal readonly CancellationToken Token;
            internal readonly object Ticket=new object();
            readonly Result previous;
            internal Job(long generation,ModifierStack stack,GeometryProfile profile,Result last)
            {
                Generation=generation;
                Revision=stack.Revision;
                ProfileRevision=profile.Revision;
                Points=profile.Corners.Select(p=>p.xy).ToArray();
                Depth=profile.Depth;
                Nodes=stack.Nodes.ToArray();
                Token=cancel.Token;
                previous=last;
            }
            internal bool Matches(ModifierStack stack,GeometryProfile profile) =>
                stack.Revision==Revision && profile.Revision==ProfileRevision && profile.Depth.Equals(Depth)
                && stack.Nodes.SequenceEqual(Nodes) && profile.Corners.Select(p=>p.xy).SequenceEqual(Points);

            internal Result Compute()
            {
                Token.ThrowIfCancellationRequested();
                if(!ModifierStack.Validate(Nodes,out var error)) throw new InvalidOperationException(error);
                var next=new Result(Ticket);
                int hash=Depth.GetHashCode();
                foreach(var p in Points) hash=unchecked(hash*397 ^ p.GetHashCode());
                if(!previous.Values.TryGetValue(Modifier.Source,out var root) || root.Hash!=hash ||
                   root.Evaluator!=Version || !root.Depth.Equals(Depth) || !root.Points.SequenceEqual(Points))
                    root=new Output(default,Points,Depth,null,hash);
                next.Values.Add(Modifier.Source,root);
                foreach(var n in Nodes)
                {
                    Token.ThrowIfCancellationRequested();
                    var input=next.Values[n.input];
                    if(!previous.Values.TryGetValue(n.id,out var value) || value.Evaluator!=Version ||
                        value.Input!=input || !value.Node.Equals(n))
                    {
                        value=Evaluate(n,input);
                        next.Changed.Add(n.id);
                    }
                    next.Values.Add(n.id,value);
                }
                return next;
            }

            static Output Evaluate(Modifier n,Output input)
            {
                var points=input.Points;
                if(!n.enabled) return new Output(n,n.Output==ResultKind.Profile ? points : Array.Empty<Vector2>(),input.Depth,input);
                Vector2[] result;
                if(n.Output==ResultKind.Profile)
                    result=points.Select(p=>n.kind==ModifierKind.Offset ? p+n.amount : Vector2.Scale(p,n.amount)).ToArray();
                else
                {
                    var lo=points.Aggregate(Vector2.Min);
                    var hi=points.Aggregate(Vector2.Max);
                    var margin=Vector2.one*n.amount.x;
                    result=n.kind==ModifierKind.TrimFrame ? new[]{lo,hi,lo-margin,hi+margin} : new[]{lo,hi};
                }
                if(result.Any(p=>float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsInfinity(p.x)||float.IsInfinity(p.y)) ||
                    (n.Output==ResultKind.Profile && result.Distinct().Count()!=result.Length))
                    throw new InvalidOperationException("Unusable coordinates from "+n.id);
                return new Output(n,result,input.Depth,input);
            }
            public void Dispose() { cancel.Cancel(); cancel.Dispose(); }
        }

        readonly ModifierStack stack;
        readonly GeometryProfile profile;
        readonly int thread=Thread.CurrentThread.ManagedThreadId;
        long generation;
        Job current;
        internal Result Last {get;private set;}=new Result();
        internal ModifierEvaluation(ModifierStack s) { stack=s; profile=s.GetComponent<GeometryProfile>(); }
        internal Job Begin()
        {
            Dispose();
            return current=new Job(generation,stack,profile,Last);
        }
        internal bool Publish(Job job,Result result)
        {
            if(Thread.CurrentThread.ManagedThreadId!=thread || job==null || job!=current || job.Generation!=generation || result?.Ticket!=job.Ticket ||
                job.Token.IsCancellationRequested || !stack || !profile || !job.Matches(stack,profile)) return false;
            Last=result;
            Dispose();
            return true;
        }
        public void Dispose() { generation++; current?.Dispose(); current=null; }
    }
}

