using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Forma.Editor.ModifierEvaluation;

namespace Forma.Editor
{
    [InitializeOnLoad]
#if UNITY_6000_7_OR_NEWER
// Retain editor subscriptions across play mode. State is explicitly managed.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class ModifierPreview
    {
        internal sealed class State : IDisposable
        {
            internal readonly ModifierEvaluation Engine;
            readonly GeometryProfile profile;
            readonly ModifierStack stack;
            int revision=-1,source=-1;
            Job job;
            Task<Result> task;
            internal string Error;
            internal bool Ready=>task==null && Error==null && stack && profile &&
                revision==stack.Revision && source==profile.Revision;
            internal State(ModifierStack s)
            {
                stack=s;
                profile=s.GetComponent<GeometryProfile>();
                Engine=new ModifierEvaluation(s);
            }
            public void Dispose()
            {
                Engine.Dispose();
                job=null;
                task=null;
                revision=-1;
            }
            internal void Tick()
            {
                if(!profile) return;
                if(revision!=stack.Revision || source!=profile.Revision)
                {
                    revision=stack.Revision;
                    source=profile.Revision;
                    Error=null;
                    job=Engine.Begin();
                    task=Task.Run(job.Compute,job.Token);
                    task.ContinueWith(t=>{ _=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
                }
                if(task==null || !task.IsCompleted) return;
                try
                {
                    if(!Engine.Publish(job,task.GetAwaiter().GetResult())) revision=-1;
                }
                catch(Exception e) { Error=e.Message; Engine.Dispose(); }
                task=null;
                job=null;
                SceneView.RepaintAll();
                Updated?.Invoke();
            }
        }
        static readonly Dictionary<ModifierStack,State> active=new Dictionary<ModifierStack,State>();
        static bool scan=true;
        static double next;
        internal static event Action Updated;
        static ModifierPreview()
        {
            ModifierStack.Activated+=s=>scan=true;
            EditorApplication.update+=Tick;
            Undo.undoRedoPerformed+=Invalidate;
            AssemblyReloadEvents.beforeAssemblyReload+=Clear;
            EditorApplication.playModeStateChanged+=_=>Clear();
        }
        static void Clear()
        {
            foreach(var state in active.Values) state.Dispose();
            active.Clear();
            scan=true;
        }
        static void Invalidate()
        {
            foreach(var state in active.Values) state.Dispose();
            scan=true;
        }
        internal static State Get(ModifierStack s)
        {
            if(!active.TryGetValue(s,out var state)) active.Add(s,state=new State(s));
            return state;
        }
        static bool Eligible(ModifierStack s)=>s && s.isActiveAndEnabled &&
            !EditorUtility.IsPersistent(s) && !EditorSceneManager.IsPreviewScene(s.gameObject.scene);
        static void Tick()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.timeSinceStartup<next) return;
            next=EditorApplication.timeSinceStartup+.08;
            if(scan)
            {
                scan=false;
#if UNITY_6000_7_OR_NEWER
                foreach(var s in UnityEngine.Object.FindObjectsByType<ModifierStack>())
#else
                foreach(var s in UnityEngine.Object.FindObjectsByType<ModifierStack>(FindObjectsSortMode.None))
#endif
                    if(Eligible(s)) Get(s);
            }
            List<ModifierStack> dead=null;
            foreach(var pair in active)
            {
                if(Eligible(pair.Key)) pair.Value.Tick();
                else (dead??=new List<ModifierStack>()).Add(pair.Key);
            }
            if(dead==null) return;
            foreach(var s in dead) { active[s].Dispose(); active.Remove(s); }
        }
    }
}



