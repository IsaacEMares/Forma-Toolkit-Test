using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Forma.Editor
{
    public sealed class SandboxWindow : EditorWindow
    {
        [Serializable] sealed class StackCopy
        {
            public int revision=0;
            public List<Modifier> nodes=new List<Modifier>();
        }
        static string Branches=>Path.Combine(RecoveryJournal.Root,"Branches");
        public static string SaveCopy(string source,string changes)
        {
            string id=Guid.NewGuid().ToString("N");
            var path=Path.Combine(Branches,id);
            RecoveryJournal.Write(Path.Combine(path,"source.json"),source);
            RecoveryJournal.Write(Path.Combine(path,"changes.txt"),changes);
            return id;
        }
        public static SourceBranch PreviewTrim(SourceBranch source,float margin)
        {
            var copy=JsonUtility.FromJson<SourceBranch>(JsonUtility.ToJson(source));
            foreach(var entry in copy.Index().Values)
            {
                if(entry.ReadOnly) throw new InvalidOperationException("Unknown source schema. Read-only.");
                if(entry.profileRevision<0) continue;
                var stack=string.IsNullOrEmpty(entry.stack)?new StackCopy():JsonUtility.FromJson<StackCopy>(entry.stack);
                var trim=Modifier.Create(ModifierKind.TrimFrame);
                trim.amount.x=margin;
                stack.nodes.Add(trim);
                if(!ModifierStack.Validate(stack.nodes,out var problem)) throw new InvalidOperationException(problem);
                entry.stackRevision=++stack.revision;
                entry.stack=JsonUtility.ToJson(stack);
            }
            return copy;
        }

        [MenuItem("Tools/Forma/Sandbox and Recovery")]
        public static void Open()=>GetWindow<SandboxWindow>("Forma Sandbox");
        string[] files=Array.Empty<string>(),pending=Array.Empty<string>();
        int left,right;
        string report="",reviewed;
        float margin=.1f;
        Vector2 scroll;
        void OnEnable()=>Refresh();
        void Refresh()
        {
            files=Directory.Exists(Branches)?Directory.GetDirectories(Branches)
                .Where(d=>Guid.TryParseExact(Path.GetFileName(d),"N",out _) && File.Exists(Path.Combine(d,"source.json")))
                .OrderByDescending(d=>Directory.GetCreationTimeUtc(d)).Select(Path.GetFileName).ToArray():Array.Empty<string>();
            pending=RecoveryJournal.Pending();
            left=0; right=files.Length>1?1:0; reviewed=null;
        }
        string Read(int index)=>File.ReadAllText(Path.Combine(Branches,files[index],"source.json"));
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            try
            {
                EditorGUILayout.LabelField("Private source copies",EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Select saved scene records. Preview adds a trim command to a separate copy. No external scripts run and no live assets are changed.",MessageType.Info);
                if(GUILayout.Button("Capture selection"))
                {
                    var records=Selection.gameObjects.Select(g=>g.GetComponent<FormaRecord>()).Where(r=>r).ToArray();
                    if(records.Length==0) throw new InvalidOperationException("Select a scene object with a Forma record.");
                    var data=SourceBranch.Snapshot(records);
                    report="Saved "+SaveCopy(JsonUtility.ToJson(data,true),"Original snapshot");
                    Refresh();
                }
                if(files.Length>0)
                {
                    left=EditorGUILayout.Popup("Source",left,files);
                    right=EditorGUILayout.Popup("Compare with",right,files);
                    if(GUILayout.Button("Compare by ID"))
                    {
                        var diff=JsonUtility.FromJson<SourceBranch>(Read(left)).Compare(JsonUtility.FromJson<SourceBranch>(Read(right)));
                        report=diff.Length==0?"Identical sources.":string.Join("\n",diff);
                    }
                    margin=EditorGUILayout.FloatField("Trim margin (m)",margin);
                    if(GUILayout.Button("Preview trim on a new copy"))
                    {
                        var data=JsonUtility.FromJson<SourceBranch>(Read(left));
                        var preview=PreviewTrim(data,margin);
                        var diff=preview.Compare(data);
                        if(diff.Length==0) throw new InvalidOperationException("Choose a copy with geometry profiles.");
                        report="Preview "+SaveCopy(JsonUtility.ToJson(preview,true),"Trim from "+files[left])+"\n"+string.Join("\n",diff);
                        Refresh();
                    }
                    if(GUILayout.Button("Migrate a copy"))
                    {
                        var migrated=SourceBranch.Migrate(Read(left),out var changes);
                        report=changes.Length==0?"Already current.":SaveCopy(migrated,"From "+files[left]+"\n"+changes)+"\n"+changes;
                        Refresh();
                    }
                }
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Interrupted writes   "+pending.Length,EditorStyles.boldLabel);
                if(GUILayout.Button("Refresh list")) Refresh();
                foreach(string id in pending)
                {
                    EditorGUILayout.LabelField(id);
                    if(GUILayout.Button("Review recovery"))
                        reviewed=RecoveryJournal.Recover(id,false,out report)?id:null;
                    if(reviewed==id && GUILayout.Button("Restore verified sources"))
                    {
                        RecoveryJournal.Recover(id,true,out report);
                        Refresh();
                    }
                }
            }
            catch(Exception e) when (!(e is ExitGUIException)) { report=e.Message; }
            if(!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report,MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }
}
