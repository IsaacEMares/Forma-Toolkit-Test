using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.PackageManager;
using UnityEngine.Rendering;

namespace Forma.Editor
{
    internal sealed class Entry
    {
        internal readonly string title, id, detail, version;
        internal readonly bool issue;
        internal Entry(string title, string id, string detail, string version = null, bool issue = false)
        {
            this.title = title;
            this.id = id;
            this.detail = detail;
            this.version = version;
            this.issue = issue;
        }

        internal bool Matches(string filter) =>
            (title + " " + id + " " + detail).IndexOf(filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class Catalog
    {
        const string Prefix = "com.forma.";
        static readonly Dictionary<string, string> Planned = new Dictionary<string, string> {
            {"cut", "Shape Cutter|Editable doors, windows and profiles. Requires Core."},
            {"build", "Architecture|Rooms, roofs and linked walls. Requires Core and Shape Cutter."},
            {"world", "World|Terrain, weather and streaming. Requires Core."},
            {"simulation", "Simulation|Damage, physics and interaction. Requires Core."},
            {"gameplay", "Gameplay|Characters and game systems. Requires Core."},
            {"presentation", "Presentation|Materials, lighting and audio. Requires Core."},
            {"engineering", "Engineering|LOD, optimization and export. Requires Core."},
            {"intelligence", "Intelligence|Scene inspection and automation. Requires Core."}
        };

        internal static string Pipeline {
            get {
                var asset = GraphicsSettings.currentRenderPipeline;
                if (!asset) return "Built-in";
                string type = asset.GetType().Name;
                return type == "UniversalRenderPipelineAsset" ? "URP" :
                    type == "HDRenderPipelineAsset" ? "HDRP" : type;
            }
        }

        internal static List<Entry> Scan()
        {
            var packages = PackageInfo.GetAllRegisteredPackages().ToDictionary(p => p.name);
            var result = new List<Entry>();
            foreach (var p in packages.Values.Where(p => p.name.StartsWith(Prefix, StringComparison.Ordinal))
                .OrderBy(p => p.name == Prefix + "core" ? 0 : 1).ThenBy(p => p.name))
            {
                var missing = p.dependencies.Where(d => !packages.ContainsKey(d.name))
                    .Select(d => d.name + " " + d.version).ToArray();
                string status = missing.Length > 0 ? "Missing " + string.Join(", ", missing)
                    : p.name == Prefix + "core" ? "Hub, object records and module checks."
                    : "Package registered. See Package Manager for details.";
                result.Add(new Entry(p.displayName ?? p.name,p.name,status,p.version,missing.Length > 0));
            }
            if (!packages.ContainsKey(Prefix + "core"))
                result.Add(new Entry("Forma Core", Prefix+"core", "Package registration missing.", null, true));
            foreach (var pair in Planned)
            {
                if (packages.ContainsKey(Prefix + pair.Key)) continue;
                var parts = pair.Value.Split('|');
                result.Add(new Entry(parts[0], Prefix+pair.Key,parts[1]));
            }
            return result;
        }
    }
}


