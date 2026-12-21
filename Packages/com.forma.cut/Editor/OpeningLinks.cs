using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Forma.Cut.Editor
{
    public static partial class OpeningLinks
    {
        internal static readonly string[] Groups={"Width","Height","Sill","Outline","Depth","Frame"};
        public static OpeningDefinition Find(string guid)=>string.IsNullOrEmpty(guid)?null:
            AssetDatabase.LoadAssetAtPath<OpeningDefinition>(AssetDatabase.GUIDToAssetPath(guid));
        static string Key(OpeningDefinition asset)
        {
            string path=AssetDatabase.GetAssetPath(asset);
            if(!asset || !path.StartsWith("Assets/",StringComparison.Ordinal) || !AssetDatabase.IsMainAsset(asset))
                throw new ArgumentException("Choose a saved Forma opening definition in Assets.");
            return AssetDatabase.AssetPathToGUID(path);
        }
        internal static void BindReferences(WallAuthoring wall,WallDocument doc)
        {
            var refs=doc.openings.Select(o=>o.link).Where(s=>!string.IsNullOrEmpty(s))
                .Distinct().OrderBy(s=>s,StringComparer.Ordinal).Select(Find).ToArray();
            if(refs.Any(a=>!a)) throw new ArgumentException("Missing definition. Restore the asset or detach the opening.");
            if(wall.definitions!=null && refs.SequenceEqual(wall.definitions)) return;
            Undo.RegisterCompleteObjectUndo(wall,"Index opening definitions");
            wall.definitions=refs;
            if(PrefabUtility.IsPartOfPrefabInstance(wall)) PrefabUtility.RecordPrefabInstancePropertyModifications(wall);
            EditorUtility.SetDirty(wall);
        }
        static Opening Clone(Opening o)=>JsonUtility.FromJson<Opening>(JsonUtility.ToJson(o));
        static void MarkLocal(Opening prior,Opening item)
        {
            void Mark(string field)
            {
                if(!item.overrides.Contains(field)) item.overrides.Add(field);
            }
            if(prior.Size.x!=item.Size.x) Mark("Width");
            if(prior.Size.y!=item.Size.y) Mark("Height");
            if(prior.origin.y!=item.origin.y) Mark("Sill");
            var scaled=Clone(prior);
            if(!scaled.Size.Equals(item.Size)) scaled.Resize(item.Size);
            if(!scaled.points.SequenceEqual(item.points) || prior.chordError!=item.chordError ||
                prior.segmentLimit!=item.segmentLimit) Mark("Outline");
            if(prior.depthMode!=item.depthMode || prior.profile!=item.profile || prior.inset!=item.inset ||
                prior.recessDepth!=item.recessDepth || prior.stepFraction!=item.stepFraction) Mark("Depth");
            if(prior.framed!=item.framed || prior.frameOffset!=item.frameOffset || prior.frameWidth!=item.frameWidth ||
                prior.frameThickness!=item.frameThickness || prior.jamb!=item.jamb || prior.omitSill!=item.omitSill) Mark("Frame");
        }
        internal static bool Local(WallAuthoring wall,WallDocument doc,out string error)
        {
            error=null;
            if(doc.openings==null || !doc.openings.Any(o=>!string.IsNullOrEmpty(o?.link))) return true;
            if(!wall.Read(out var old,out error)) return false;
            try
            {
                foreach(var o in doc.openings.Where(x=>!string.IsNullOrEmpty(x?.link)))
                {
                    var asset=Find(o.link);
                    if(!asset) throw new ArgumentException("Missing definition. Restore it or detach the opening.");
                    var prior=old.openings.Find(x=>x.id==o.id);
                    if(prior==null || prior.link!=o.link) throw new ArgumentException("Use the Links panel to link an opening.");
                    MarkLocal(prior,o);
                    if(doc.width!=old.width && asset.Rules.proportionalWidth && !o.overrides.Contains("Width"))
                        o.Resize(new Vector2(doc.width*asset.Read().Size.x/asset.ReferenceWidth,o.Size.y));
                }
                CheckRules(doc,null,default);
                return true;
            }
            catch(Exception ex) { error=ex.Message; return false; }
        }
        static void CheckRules(WallDocument doc,string key,OpeningRules proposed)
        {
            var loops=doc.openings.Where(x=>x.enabled).ToDictionary(x=>x,x=>x.Outline());
            foreach(var item in doc.openings.Where(o=>!string.IsNullOrEmpty(o.link)))
            {
                var asset=Find(item.link);
                if(!asset) throw new ArgumentException("Missing opening definition.");
                var rules=item.link==key?proposed:asset.Rules;
                if(!(rules.minimumSpacing>=0 && rules.minimumHostWidth>=0) ||
                    float.IsInfinity(rules.minimumSpacing+rules.minimumHostWidth))
                    throw new ArgumentException("Use finite, non-negative spacing and wall width.");
                if(doc.width<rules.minimumHostWidth)
                    throw new ArgumentException("Wall is narrower than the required "+rules.minimumHostWidth+" m.");
                if(!item.enabled || rules.minimumSpacing==0) continue;
                foreach(var pair in loops)
                    if(pair.Key!=item && WallLoop.Conflict(loops[item],pair.Value,
                        Mathf.Max(0,rules.minimumSpacing-doc.Tolerance)))
                        throw new ArgumentException("Leave at least "+rules.minimumSpacing+" m between openings.");
            }
        }
        static void Resolve(Opening target,Opening master,OpeningRules rules,float basis,float hostWidth)
        {
            if(target.kind!=master.kind) throw new ArgumentException("Match door and window types.");
            bool Keep(string field)=>target.overrides.Contains(field);
            float width=rules.proportionalWidth?master.Size.x*hostWidth/basis:master.Size.x;
            var size=new Vector2(Keep("Width")?target.Size.x:width,Keep("Height")?target.Size.y:master.Size.y);
            if(rules.fixedSill && !Keep("Sill")) target.origin.y=master.origin.y;
            if(!Keep("Outline"))
            {
                var copy=Clone(master);
                var ids=new Dictionary<string,string>();
                for(int i=0;i<copy.points.Length;i++)
                    ids.Add(copy.points[i].id,i<target.points.Length?target.points[i].id:Guid.NewGuid().ToString("N"));
                string Remap(string id)=>!string.IsNullOrEmpty(id) && ids.TryGetValue(id,out var value)?value:null;
                for(int i=0;i<copy.points.Length;i++)
                {
                    ref var p=ref copy.points[i];
                    p.id=Remap(p.id); p.parentStart=Remap(p.parentStart); p.parentEnd=Remap(p.parentEnd);
                    p.offsetParent=Remap(p.offsetParent);
                }
                target.points=copy.points;
                target.chordError=master.chordError; target.segmentLimit=master.segmentLimit;
            }
            if(!target.Size.Equals(size)) target.Resize(size);
            if(!Keep("Depth"))
            {
                target.depthMode=master.depthMode; target.recessDepth=master.recessDepth;
                target.profile=master.profile; target.inset=master.inset; target.stepFraction=master.stepFraction;
            }
            if(!Keep("Frame"))
            {
                target.framed=master.framed; target.frameWidth=master.frameWidth; target.frameOffset=master.frameOffset;
                target.frameThickness=master.frameThickness; target.omitSill=master.omitSill; target.jamb=master.jamb;
            }
        }

        public static OpeningDefinition Create(string path,Opening source,float hostWidth,OpeningRules rules)
        {
            if(!path.StartsWith("Assets/",StringComparison.Ordinal) || !path.EndsWith(".asset",StringComparison.Ordinal) ||
                !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)) || System.IO.File.Exists(path))
                throw new ArgumentException("Choose a new .asset path under Assets.");
            var asset=ScriptableObject.CreateInstance<OpeningDefinition>();
            asset.Capture(source,hostWidth,rules);
            AssetDatabase.CreateAsset(asset,path);
            return asset;
        }
    }
}
