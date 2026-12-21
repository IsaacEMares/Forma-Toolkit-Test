using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Forma.Cut.Editor
{
    sealed partial class OpeningInspector
    {
        bool showLinks;
        OpeningDefinition chosen;
        OpeningRules linkRules;
        int arrayCount=1;
        float gap=.2f;
        [NonSerialized] OpeningLinks.Batch batch;
        [NonSerialized] string settingsKey;
        [NonSerialized] int flags;

        void Stage(OpeningLinks.Batch plan)
        {
            CancelDrag();
            message=null;
            batch=plan;
            SceneView.RepaintAll(); Repaint();
        }
        void RulesPanel()
        {
            linkRules.proportionalWidth=EditorGUILayout.Toggle("Proportional width",linkRules.proportionalWidth);
            linkRules.fixedSill=EditorGUILayout.Toggle("Fixed sill",linkRules.fixedSill);
            linkRules.minimumHostWidth=EditorGUILayout.FloatField("Min wall width (m)",linkRules.minimumHostWidth);
            linkRules.minimumSpacing=EditorGUILayout.FloatField("Min spacing (m)",linkRules.minimumSpacing);
        }
        void LinksPanel(WallDocument d,Opening o)
        {
            var wall=Proxy.Wall;
            showLinks=EditorGUILayout.Foldout(showLinks,"Linked openings",true);
            if(!showLinks) return;
            try
            {
                bool linked=!string.IsNullOrEmpty(o.link);
                var asset=linked?OpeningLinks.Find(o.link):null;
                string key=o.id+":"+o.link+":"+wall.Record.Revision;
                if(settingsKey!=key)
                {
                    settingsKey=key;
                    linkRules=asset?asset.Rules:default;
                    flags=0;
                    for(int i=0;i<OpeningLinks.Groups.Length;i++)
                        if(o.overrides.Contains(OpeningLinks.Groups[i])) flags|=1<<i;
                }
                if(!linked)
                {
                    chosen=(OpeningDefinition)EditorGUILayout.ObjectField("Definition",chosen,typeof(OpeningDefinition),false);
                    if(!chosen)
                    {
                        RulesPanel();
                        if(GUILayout.Button("Save new definition"))
                        {
                            var path=EditorUtility.SaveFilePanelInProject("New opening definition","Opening definition","asset","Choose a new asset name");
                            if(!string.IsNullOrEmpty(path)) chosen=OpeningLinks.Create(path,o,d.width,linkRules);
                        }
                        return;
                    }
                    arrayCount=EditorGUILayout.IntField("Total including this",arrayCount);
                    if(arrayCount>1) gap=EditorGUILayout.FloatField("Gap to next (m)",gap);
                    if(GUILayout.Button("Preview link / array")) Stage(OpeningLinks.Link(wall,o.id,chosen,arrayCount,gap));
                    return;
                }
                using(new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("Definition",asset,typeof(OpeningDefinition),false);
                if(GUILayout.Button("Detach as local copy")) Stage(OpeningLinks.Variant(wall,o.id,null));
                if(!asset) { EditorGUILayout.HelpBox("Definition missing. Detach to keep this shape.",MessageType.Warning); return; }
                EditorGUILayout.HelpBox("Edits here stay local. Publish to update linked openings. Other instances keep their overrides.",MessageType.Info);
                flags=EditorGUILayout.MaskField("Local overrides",flags,OpeningLinks.Groups);
                if(GUILayout.Button("Preview override changes"))
                    Stage(OpeningLinks.Variant(wall,o.id,OpeningLinks.Groups.Where((_,i)=>(flags&(1<<i))!=0).ToArray()));
                EditorGUILayout.LabelField("Master settings",EditorStyles.boldLabel);
                RulesPanel();
                if(GUILayout.Button("Preview this opening as master")) Stage(OpeningLinks.Publish(wall,o.id,linkRules));
            }
            catch(Exception ex) { message=ex.Message; }
        }
        void BatchPanel()
        {
            EditorGUILayout.LabelField("Preview • "+batch.Count+" openings on "+batch.entries.Count+" walls",EditorStyles.boldLabel);
            if(batch.master!=null) EditorGUILayout.HelpBox("Publishing replaces the definition and clears this source's local overrides. Save affected scenes together.",MessageType.Info);
            foreach(var e in batch.entries)
            {
                if(!e.wall) { EditorGUILayout.HelpBox("Wall unloaded. Cancel and preview again.",MessageType.Warning); continue; }
                EditorGUILayout.LabelField(e.wall.gameObject.scene.name+" / "+e.wall.name,EditorStyles.boldLabel);
                foreach(var o in e.affected)
                {
                    EditorGUILayout.LabelField(o.kind+" "+o.id.Substring(0,Math.Min(6,o.id.Length)),
                        o.Size.x.ToString("0.###")+" × "+o.Size.y.ToString("0.###")+" m");
                    if(o.overrides.Count>0) EditorGUILayout.LabelField("Keep "+string.Join(", ",o.overrides),EditorStyles.wordWrappedMiniLabel);
                }
            }
            if(!batch.Ready) EditorGUILayout.HelpBox(batch.Error,MessageType.Error);
            using(new EditorGUI.DisabledScope(!batch.Ready))
                if(GUILayout.Button(batch.master!=null?"Publish to all listed walls":"Apply to this wall"))
                {
                    var pending=batch;
                    batch=null;
                    pending.Commit(out message);
                    settingsKey=null;
                    Repaint(); SceneView.RepaintAll();
                    return;
                }
            if(GUILayout.Button("Cancel preview")) ClearPreview();
        }
        void DrawBatch()
        {
            if(Event.current.type!=EventType.Repaint) return;
            foreach(var e in batch.entries)
            {
                if(!e.wall) continue;
                using(new Handles.DrawingScope(e.conflict==null?Color.cyan:Color.red,e.wall.transform.localToWorldMatrix))
                    foreach(var o in e.affected)
                    {
                        Vector2[] path;
                        try { path=o.Outline(); }
                        catch(ArgumentException) { continue; }
                        for(int i=0;i<path.Length;i++) Handles.DrawLine(path[i],path[(i+1)%path.Length],4);
                    }
            }
        }
    }

    [CustomEditor(typeof(OpeningDefinition))]
    sealed class DefinitionInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var asset=(OpeningDefinition)target;
            try
            {
                var o=asset.Read();
                EditorGUILayout.LabelField(o.kind+"  /  "+o.Size.x+" × "+o.Size.y+" m");
                OpeningPreset.Draw(GUILayoutUtility.GetRect(1,130),o);
                EditorGUILayout.LabelField("Min wall width",asset.Rules.minimumHostWidth+" m");
                EditorGUILayout.LabelField("Min spacing",asset.Rules.minimumSpacing+" m");
                EditorGUILayout.HelpBox("Select a linked opening to preview and publish master changes.",MessageType.Info);
            }
            catch(Exception ex) { EditorGUILayout.HelpBox(ex.Message,MessageType.Warning); }
        }
    }
}
