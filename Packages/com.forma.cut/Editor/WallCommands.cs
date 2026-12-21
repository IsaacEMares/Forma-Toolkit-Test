using System;
using System.Linq;
using System.Text;
using Forma.Editor;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Forma.Cut.Editor
{
    [InitializeOnLoad]
    public static class WallCommands
    {
        sealed class Codec : IFormaCodec
        {
            public object Create()=>new WallDocument();
            public object Read(int version,byte[] bytes)=>JsonUtility.FromJson<WallDocument>(Encoding.UTF8.GetString(bytes));
            public byte[] Write(object value)=>Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
        }
        static WallCommands()
        {
            var lease=FormaSdk.Register(new FormaProvider(WallDocument.Provider,1,AdapterArea.General,1,1,new Codec(),
                Capability.Command("replace",1,(old,input)=>JsonUtility.FromJson<WallDocument>(input)),
                Capability.Validator("wall",1,v=>((WallDocument)v).Validate(out var issue)?null:issue),
                Capability.Inspector("dimensions",1,v=>
                {
                    var doc=(WallDocument)v;
                    return $"{doc.width} × {doc.height} × {doc.thickness} m   /   {doc.openings.Count} openings";
                })));
            AssemblyReloadEvents.beforeAssemblyReload+=lease.Dispose;
            Undo.undoRedoPerformed+=Reload;
            EditorSceneManager.sceneOpened+=(s,mode)=>EditorApplication.delayCall+=Reload;
        }
        static void Reload()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach(var wall in Resources.FindObjectsOfTypeAll<WallAuthoring>())
                if(wall && wall.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(wall) && wall.isActiveAndEnabled) wall.Refresh();
            SceneView.RepaintAll();
        }
        public static bool Editable(WallAuthoring wall)=>wall && !EditorApplication.isPlayingOrWillChangePlaymode &&
            wall.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(wall) &&
            FormaSdk.CanEditSource(wall.gameObject) &&
            wall.Record && wall.Record.SchemaVersion==FormaRecord.Schema &&
            !wall.Record.IsProtected("geometry") && !wall.Record.IsProtected(WallDocument.Provider) &&
            (wall.gameObject.hideFlags&HideFlags.NotEditable)==0;

        [MenuItem("Tools/Forma/Shape Cutter/Create Wall")]
        static void Menu()=>ShowWall(false);
        [MenuItem("Tools/Forma/Shape Cutter/Create Example Wall")]
        static void Example()=>ShowWall(true);
        static void ShowWall(bool example)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
            { EditorUtility.DisplayDialog("Forma","Create a wall in a regular scene in Edit Mode.","OK"); return; }
            var wall=CreateWall(example);
            Selection.activeGameObject=wall.gameObject;
            if(SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.Frame(new Bounds(wall.transform.position+new Vector3(3,1.5f,0),new Vector3(6,3,1)),false);
        }

        public static WallAuthoring CreateWall(bool example=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Create walls in a regular scene in Edit Mode.");
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            var go=new GameObject("Forma Wall");
            Undo.RegisterCreatedObjectUndo(go,"Create Forma wall");
            var wall=Undo.AddComponent<WallAuthoring>(go);
            var doc=new WallDocument();
            if(example)
            {
                doc.openings.Add(Opening.Rectangle(doc.id,OpeningKind.Door,new Vector2(1,0),new Vector2(1.2f,2.2f)));
                doc.openings.Add(Opening.Rectangle(doc.id,OpeningKind.Door,new Vector2(2.5f,0),new Vector2(1.2f,2.2f)));
                doc.openings.Add(Opening.Rectangle(doc.id,OpeningKind.Window,new Vector2(4,1),Vector2.one));
            }
            if(!Apply(wall,doc,0,out var error))
            { Undo.RevertAllDownToGroup(group); throw new InvalidOperationException(error); }
            Undo.CollapseUndoOperations(group);
            return wall;
        }

        static GameObject Child(WallAuthoring wall,string name)
        {
            var go=new GameObject(name);
            if(go.scene!=wall.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,wall.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(go,"Create wall child");
            Undo.SetTransformParent(go.transform,wall.transform,"Attach wall child");
            go.transform.hideFlags|=HideFlags.NotEditable;
            return go;
        }
        public static void Repair(WallAuthoring wall)
        {
            if(!Editable(wall)||!wall.Read(out var doc,out _)) return;
            if(!wall.Surface) Undo.AddComponent<WallSurface>(Child(wall,"Generated surface"));
            var proxies=wall.Proxies;
            foreach(var o in doc.openings)
            {
                if(proxies.Any(p=>p.Id==o.id)) continue;
                var proxy=Undo.AddComponent<OpeningProxy>(Child(wall,o.kind+" "+o.id.Substring(0,Math.Min(o.id.Length,6))));
                Undo.RecordObject(proxy,"Restore opening ID");
                proxy.Initialize(o.id);
                EditorUtility.SetDirty(proxy);
            }
            wall.Refresh();
            SceneView.RepaintAll();
        }

        public static bool Apply(WallAuthoring wall,WallDocument doc,int expected,out string error)
            =>ApplyResolved(wall,doc,expected,false,out error);

        internal static bool ApplyResolved(WallAuthoring wall,WallDocument doc,int expected,bool batch,out string error)
        {
            error="Select an editable wall in the current stage.";
            if(!Editable(wall) || doc==null || wall.Record.Revision!=expected) return false;
            if(!batch && !OpeningLinks.Local(wall,doc,out error)) return false;
            if(!doc.Validate(out error)) return false;
            if(wall.Record.Payloads.Any(p=>p.providerId==WallDocument.Provider) &&
                (!wall.Read(out var source,out error) || source.id!=doc.id))
            { error="Wall identity or format changed. Refresh first."; return false; }
            if(!FormaSdk.Prepare(wall.Record,WallDocument.Provider,CapabilityKind.Command,"replace",1,
                JsonUtility.ToJson(doc),expected,out var tx,out error)) return false;
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try
            {
                if(!tx.Commit(out _,out error)) return false;
                OpeningLinks.BindReferences(wall,doc);
                Repair(wall);
                if(wall.Issue!=null) throw new InvalidOperationException(wall.Issue);
                Undo.SetCurrentGroupName("Edit Forma wall");
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch(Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                error=ex.Message;
                return false;
            }
            finally { Undo.IncrementCurrentGroup(); }
        }

        public static bool Add(WallAuthoring wall,OpeningKind kind,out OpeningProxy proxy,out string error)
        {
            proxy=null;
            error="Select an editable wall.";
            if(!Editable(wall) || !wall.Read(out var doc,out error)) return false;
            bool door=kind==OpeningKind.Door;
            var opening=Opening.Rectangle(doc.id,kind,new Vector2(0,door?0:1),door?new Vector2(1.2f,2.2f):Vector2.one);
            doc.openings.Add(opening);
            var positions=new[]{door?1f:4f,.1f}.Concat(doc.openings.Where(o=>o!=opening && o.enabled)
                .Select(o=>o.origin.x+o.Size.x+.2f).OrderBy(x=>x));
            foreach(var x in positions)
            {
                opening.origin.x=x;
                if(!doc.Validate(out _)) continue;
                if(!Apply(wall,doc,wall.Record.Revision,out error)) return false;
                proxy=wall.Proxies.First(p=>p.Id==opening.id);
                return true;
            }
            error="No room for the default opening. Resize the wall or move existing openings.";
            return false;
        }
    }
}
