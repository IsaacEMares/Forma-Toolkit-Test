using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Forma.Editor;

public static class FormaCheck
{
    static void Require(bool pass, string label) {
        if (!pass) throw new Exception("FORMA FAILED " + label);
        Debug.Log("FORMA PASS " + label);
    }
    public static void Run() {
        FormaHub.Open();
        var hub = EditorWindow.GetWindow<FormaHub>();
        try {
            if (hub.rootVisualElement.childCount == 0) hub.CreateGUI();
            var root = hub.rootVisualElement;
            var field = root.Q<ToolbarSearchField>();
            bool Has(string term) => root.Query<Label>().ToList().Any(l=>l.text!=null && l.text.Contains(term));
            Require(Has("Dependencies present"), "Core alone");
            Require(Has("Module manager"), "Tools view");
            field.value = "dOoRs";
            Debug.Log("FORMA visible " + string.Join(", ", root.Query<Label>().ToList().Select(l=>l.text)));
            Require(Has("Shape Cutter") && Has("Requires Core") && Has("Planned"), "Optional provider absent and search");
            field.value = "no such command";
            Require(Has("No matches"), "Empty results");
            field.value = "core";
            Require(Has("0.6.0"), "Core version");
            Require(AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.forma.core/Editor/Hub.uss")!=null,"Stylesheet");
        } finally { hub.Close(); }
    }
}






