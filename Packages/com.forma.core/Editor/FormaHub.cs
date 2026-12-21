using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.ShortcutManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Forma.Editor
{
    public sealed class FormaHub : EditorWindow
    {
        const string Path = "Packages/com.forma.core/Editor/Hub.uss";
        [SerializeField] int tab;
        List<Entry> entries;
        ToolbarSearchField search;
        ScrollView body;
        Label pipeline, summary, time;
        Button[] tabs;
        string failure;

        [MenuItem("Tools/Forma/Hub")]
        [Shortcut("Forma/Open Hub", KeyCode.F, ShortcutModifiers.Action | ShortcutModifiers.Alt | ShortcutModifiers.Shift)]
        public static void Open() => ShowPage(0);

        internal static void ShowPage(int index)
        {
            var window = GetWindow<FormaHub>();
            window.titleContent = new GUIContent("Forma Hub");
            window.minSize = new Vector2(400,390);
            window.Show();
            window.Focus();
            window.SelectTab(index);
        }

        void OnEnable() => Events.registeredPackages += PackagesChanged;
        void OnDisable() => Events.registeredPackages -= PackagesChanged;
        void PackagesChanged(PackageRegistrationEventArgs args) => ValidateCatalog();
        void OnFocus() { if (pipeline != null) pipeline.text = Catalog.Pipeline; }

        static Label Text(VisualElement parent, string value, string style)
        {
            var label = new Label(value);
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }
        static VisualElement Row(VisualElement parent, string style)
        {
            var el = new VisualElement();
            el.AddToClassList(style);
            parent.Add(el);
            return el;
        }
        static Button ActionButton(VisualElement parent, string title, Action action)
        {
            var b = new Button(action) { text = title, focusable = true };
            b.AddToClassList("forma-button");
            parent.Add(b);
            return b;
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.AddToClassList("forma");
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Path);
            if (sheet != null && !root.styleSheets.Contains(sheet)) root.styleSheets.Add(sheet);
            var header = Row(root, "bar");
            Text(header, "FORMA", "brand");
            Text(header, " /   Toolkit", "subtitle");
            pipeline = Text(header, Catalog.Pipeline, "badge");
            pipeline.tooltip = "Active render pipeline";
            Text(root,"Unity " + Application.unityVersion + "     /     " + EditorUserBuildSettings.activeBuildTarget, "meta");

            var nav = Row(root,"nav");
            tabs = new [] {
                ActionButton(nav,"Tools",()=>SelectTab(0)),
                ActionButton(nav,"Modules",()=>SelectTab(1)),
                ActionButton(nav,"Guide",()=>SelectTab(2))
            };
            search = new ToolbarSearchField { tooltip = "Filter by name, package or description" };
            search.Q<TextField>().textEdition.placeholder = "Search tools and modules";
            search.RegisterValueChangedCallback(e=>Render());
            root.Add(search);
            body = new ScrollView();
            root.Add(body);
            var footer = Row(root, "footer");
            var info = Row(footer,"column");
            summary = Text(info,"","status");
            time = Text(info,"","muted");
            ActionButton(footer,"Validate",ValidateCatalog).AddToClassList("primary");
            ValidateCatalog();
            SelectTab(tab);
        }

        void SelectTab(int value)
        {
            tab = value;
            if (body == null) return;
            search.SetValueWithoutNotify("");
            body.scrollOffset = Vector2.zero;
            Render();
        }

        internal void ValidateCatalog()
        {
            if (summary == null) return;
            failure = null;
            try { entries = Catalog.Scan(); }
            catch (Exception ex) { entries = new List<Entry>(); failure = ex.Message; }
            int issues = entries.Count(e=>e.issue);
            int count = entries.Count(e=>e.version != null);
            summary.text = failure != null ? "Scan failed" : issues > 0 ? issues + " package issues" :
                count + " installed   /   Dependencies present";
            summary.EnableInClassList("warn", failure != null || issues > 0);
            time.text = "Checked " + DateTime.Now.ToString("HH:mm:ss");
            pipeline.text = Catalog.Pipeline;
            Render();
        }

        void Card(string name,string detail,string label,Action action=null,bool warn=false)
        {
            var row = Row(body,"card");
            var col = Row(row,"column");
            Text(col,name,"title");
            Text(col,detail,"muted");
            if (action != null) ActionButton(row,label,action);
            else Text(row,label,warn?"warn":"tag");
        }

        void Render()
        {
            if (body == null || entries == null) return;
            body.Clear();
            for(int i=0;i<tabs.Length;i++) tabs[i].EnableInClassList("selected",i==tab);
            search.style.display = tab==2 ? DisplayStyle.None : DisplayStyle.Flex;
            if (failure != null) Text(body,"Could not read packages. " + failure,"warn");
            if (tab==2)
            {
                Text(body,"GETTING STARTED","section");
                Card("01   /   Find a tool","Use Tools to search actions. Tab and Enter also work without the radial menu.","");
                Card("02   /   Scene quick menu","Focus the Scene view and press " + ShortcutManager.instance.GetShortcutBinding("Forma/Scene quick menu") + ". Click a command or press Escape to close it.","");
                Card("03   /   Check modules","Validate checks registration and direct dependency presence. Unity Package Manager handles version resolution. Planned modules are not included in this release.","");
                Card("04   /   Source records","Select a scene object and choose Attach. Save the scene, then copy the occurrence ID in the Inspector. Create shared defaults from Assets > Create > Forma.","");
                Card("05   /   Geometry profile","Create a profile, select Move and drag the corner dots. Use the Inspector for exact local coordinates. This preview does not cut meshes.","");
                Card("06   /   Change shortcuts","Search for Forma in Unity’s Shortcuts window. Use an editable shortcut profile.","Edit",Shortcuts);
                return;
            }
            var q = search.value ?? "";
            int visible = 0;
            if(tab==0)
            {
                Text(body,"CORE TOOLS","section");
                void Tool(string name,string detail,string label,Action call)
                {
                    if(!new Entry(name,"",detail).Matches(q)) return;
                    Card(name,detail,label,call);
                    visible++;
                }
                if(entries.Any(e=>e.id=="com.forma.cut" && e.version!=null && !e.issue))
                    Tool("Shape Cutter wall","Create an editable wall for doors and windows.","Create",
                        ()=>EditorApplication.ExecuteMenuItem("Tools/Forma/Shape Cutter/Create Wall"));
                Tool("Geometry profile","Create a 4 × 3 m editable outline with local XY handles.","Create",GeometryInspector.Create);
                Tool("Modifier stack","Branch a selected profile into trim and collider previews.","Attach",ModifierInspector.Attach);
                Tool("SDK and compatibility","Review providers, capabilities and preserved data.","Open",ProviderWindow.Open);
                Tool("Sandbox and recovery","Compare source copies and review interrupted writes.","Open",SandboxWindow.Open);
                Tool("Selection and recipes","Save a profile query and preview modifier replay.","Create",FormaRecipe.Create);
                Tool("Anchor binding","Bind a selected attachment to a profile face, edge or socket.","Attach",AnchorInspector.Attach);
                Tool("Review anchors","Locate missing hosts, broken bindings and moved attachments.","Review",AnchorInspector.Review);
                Tool("Last transaction","Review the most recent committed edit in this editor session.","Review",Review);
                Tool("Source record","Add identity and editable data to the active scene object.","Attach",RecordMenu.Attach);
                Tool("Module manager","Inspect versions, requirements and planned tools.","Browse",()=>SelectTab(1));
                Tool("Package validation","Check direct dependencies of registered Forma modules.","Run",ValidateCatalog);
                Tool("Keyboard shortcuts","Remap the Hub and Scene quick menu.","Edit",Shortcuts);
                Tool("Quick guide","Learn the controls and interpret module status.","Read",()=>SelectTab(2));
                if (!string.IsNullOrWhiteSpace(q))
                    foreach(var e in entries.Where(e=>e.Matches(q))) { Module(e); visible++; }
            }
            else
            {
                foreach(bool installed in new [] { true,false })
                {
                    var group=entries.Where(e=>(e.version!=null || e.issue)==installed && e.Matches(q)).ToArray();
                    if(group.Length==0) continue;
                    Text(body,installed?"PROJECT PACKAGES":"PLANNED   /   NOT INCLUDED","section");
                    foreach(var e in group) { Module(e); visible++; }
                }
                ActionButton(body,"Open Unity Package Manager",()=>UnityEditor.PackageManager.UI.Window.Open(""));
            }
            if(visible==0) Text(body,"No matches. Try a shorter search.","muted");
        }
        void Module(Entry e) => Card(e.title,e.detail+"\n"+e.id,e.issue?"Check":e.version??"Planned",null,e.issue);
        static void Review()
        {
            var json=SessionState.GetString("Forma.LastCommit","");
            if(string.IsNullOrEmpty(json))
            {
                EditorUtility.DisplayDialog("Forma","No committed Forma commands this session. Drag a profile point to start.","OK");
                return;
            }
            var receipt=JsonUtility.FromJson<FormaTransaction.Receipt>(json);
            string rows=string.Join("\n",receipt.changes.Take(8).Select(c=>c.action+"  "+c.parameter+"   "+c.before+" → "+c.after));
            if(EditorUtility.DisplayDialog("Last commit   /   "+receipt.label,rows+"\n\nUse Unity Undo or Redo for history. This receipt stays unchanged after Undo.","Close","Copy receipt"))
                return;
            EditorGUIUtility.systemCopyBuffer=json;
        }

        internal static void Shortcuts()
        {
            if(!EditorApplication.ExecuteMenuItem("Edit/Shortcuts..."))
                EditorUtility.DisplayDialog("Forma","Open Unity’s Shortcuts manager and search for Forma.","OK");
        }
    }
}










