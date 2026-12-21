using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Forma.Editor
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class SceneWheel
    {
        static SceneView owner;
        static readonly string[] Labels={"Hub","Modules","Guide","Shortcuts"};

        [Shortcut("Forma/Scene quick menu",typeof(SceneView),KeyCode.F,ShortcutModifiers.Alt | ShortcutModifiers.Shift)]
        static void Toggle(ShortcutArguments args)
        {
            if(owner) { Close(); return; }
            owner=args.context as SceneView;
            if(!owner) return;
            SceneView.duringSceneGui+=Draw;
            EditorApplication.update+=Watch;
            owner.Repaint();
        }

        static void Watch() { if(!owner || EditorWindow.focusedWindow!=owner) Close(); }

        static void Close()
        {
            SceneView.duringSceneGui-=Draw;
            EditorApplication.update-=Watch;
            if(owner) owner.Repaint();
            owner=null;
        }

        static void Draw(SceneView view)
        {
            if(view!=owner) return;
            var evt=Event.current;
            if(evt.type==EventType.KeyDown && evt.keyCode==KeyCode.Escape)
            {
                evt.Use(); Close(); return;
            }
            Handles.BeginGUI();
            var c=new Vector2(view.position.width/2,view.position.height/2);
            var panel=new Rect(c.x-150,c.y-91,300,182);
            EditorGUI.DrawRect(panel,new Color(.065f,.09f,.11f,.98f));
            var style=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleCenter};
            style.normal.textColor=new Color(.39f,.91f,.76f);
            GUI.Label(new Rect(c.x-45,c.y-12,90,24),"FORMA",style);
            int selected=-1;
            for(int i=0;i<4;i++)
            {
                float angle=(i-1)*Mathf.PI/2;
                var b=new Rect(c.x+Mathf.Cos(angle)*97-46,c.y+Mathf.Sin(angle)*62-15,92,30);
                if(GUI.Button(b,Labels[i])) selected=i;
            }
            bool dismiss=evt.type==EventType.MouseDown && !panel.Contains(evt.mousePosition);
            if(evt.type==EventType.MouseDown) evt.Use();
            Handles.EndGUI();
            if(selected<0 && !dismiss) return;
            Close();
            if(selected>=0) EditorApplication.delayCall+=()=>{
                if(selected==3) FormaHub.Shortcuts(); else FormaHub.ShowPage(selected);
            };
        }
    }
}

