using System; using System.Collections.Generic; using System.IO; using System.Linq; using Godot; using HeliSim.Edge;
namespace HeliSim;

/// <summary>The radio's model list. EdgeRadio keeps only the model being flown; the others are files here, one per model, in EdgeTX's layout.</summary>
public partial class EdgeScreen
{
    /// <summary>Folder of the model list. Tests point it elsewhere.</summary>
    public static string ModelDir = "user://edge_models";
    static string Dir => ProjectSettings.GlobalizePath(ModelDir); static string FileOf(string id) => Path.Combine(Dir, id + ".yml"); static string Marker => Path.Combine(Dir, "current.txt");
    string current = "", storeError = "";

    bool Try(Action a) { try { a(); storeError = ""; return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { storeError = $"The model list could not be saved: {e.Message}"; return false; } }
    static void Write(string path, string text) { Directory.CreateDirectory(Dir); File.WriteAllText(path + ".tmp", text); File.Move(path + ".tmp", path, true); }
    static IEnumerable<string> Ids() => Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.yml").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(s => s, StringComparer.Ordinal) : Enumerable.Empty<string>();
    static string FreeId() { var used = Ids().ToHashSet(); int i = 1; while (used.Contains($"model{i:00}")) i++; return $"model{i:00}"; }
    static EdgeModel? ReadModel(string id) { try { var r = EdgeYaml.Read(File.ReadAllText(FileOf(id))); return r.Ok ? r.Model : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } }
    /// <summary>The model in the radio always wins over its file here.</summary>
    void KeepCurrent() => Try(() => { if (current == "") { current = File.Exists(Marker) ? File.ReadAllText(Marker).Trim() : ""; if (!Ids().Contains(current)) current = FreeId(); Write(Marker, current); } Write(FileOf(current), EdgeYaml.Write(M)); });
    void MakeCurrent(string id, EdgeModel m) { current = id; R.Model = m; Try(() => { Write(FileOf(id), EdgeYaml.Write(m)); Write(Marker, id); }); saveIn = 0.2f; fresh = true; }
    static string Unique(string name, IEnumerable<string> taken) { var t = taken.ToHashSet(); if (!t.Contains(name)) return name; for (int i = 2; ; i++) { string n = $"{(name.Length > 12 ? name[..12].TrimEnd() : name)} {i}"; if (!t.Contains(n)) return n; } }

    List<(string id, string name, bool current)> ModelList() { KeepCurrent(); var l = new List<(string, string, bool)>(); foreach (var id in Ids()) if (id == current) l.Add((id, M.Name, true)); else if (ReadModel(id) is { } m) l.Add((id, m.Name, false)); else l.Add((id, id + " (damaged)", false)); if (l.Count == 0) l.Add(("", M.Name, true)); return l; }
    void LoadModel(string id) { if (id == current) return; KeepCurrent(); if (ReadModel(id) is { } m) MakeCurrent(id, m); else storeError = "That model file is damaged and cannot be opened."; }
    void NewModel(EdgeModel m) { m.Name = Unique(m.Name, ModelList().Select(x => x.name)); MakeCurrent(FreeId(), m); }
    void DuplicateModel(string id) { var names = ModelList().Select(x => x.name); if ((id == current ? EdgeYaml.Read(EdgeYaml.Write(M)).Model : ReadModel(id)) is not { } m) return; m.Name = Unique(m.Name, names); Try(() => Write(FileOf(FreeId()), EdgeYaml.Write(m))); }
    void RenameModel(string id, string name) { if (id == current) { M.Name = name; KeepCurrent(); } else if (ReadModel(id) is { } m) { m.Name = name; Try(() => Write(FileOf(id), EdgeYaml.Write(m))); } }
    void DeleteModel(string id) { if (id == current) { var next = Ids().Where(i => i != id).Select(i => (i, m: ReadModel(i))).FirstOrDefault(x => x.m != null); if (next.m == null) { storeError = "No other model can be opened, so this one stays."; return; } MakeCurrent(next.i, next.m); } Try(() => File.Delete(FileOf(id))); }
}
