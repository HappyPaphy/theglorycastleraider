using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;

/// <summary>
/// Finds doorways whose floor stops short of the doorway plane (a strip with no floor inside the door wall's hole).
/// The player steps over it, but the NavMesh can't cross, so enemies can't follow through that doorway.
/// "scan" only reports; "fix" adds a thin "Doorway Floor Fill" slab of the same floor material, flush with it, from its
/// edge out to the doorway plane (the room's own objects are not changed; delete the fill to undo).
/// Write "scan" or "fix" into Library/PrisonDecor/doorway_floor_request.txt (report: doorway_floor.txt), or
/// Tools > Dungeon > Doorway Floor Gaps (Scan / Fix).
/// </summary>
public static class DoorwayFloorGaps
{
    private const string Request = "Library/PrisonDecor/doorway_floor_request.txt";
    private const string Report = "Library/PrisonDecor/doorway_floor.txt";
    private const string RoomFolder = "Assets/012-MyDungenAsset/Room";
    private const float MinGap = 0.02f, MaxGap = 0.6f;

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
        string mode = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        Run(mode == "fix");
    }

    [MenuItem("Tools/Dungeon/Doorway Floor Gaps (Scan)")]
    private static void ScanMenu() { Run(false); }

    [MenuItem("Tools/Dungeon/Doorway Floor Gaps (Fix)")]
    private static void FixMenu() { Run(true); }

    public static void Run(bool fix)
    {
        var log = new StringBuilder(fix ? "FIX\n" : "SCAN (nothing changed)\n");
        int rooms = 0, gaps = 0, fixedCount = 0, blockedCount = 0;
        // Base prefabs before their variants: a variant then inherits the base's fill instead of getting a second one
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { RoomFolder }).Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(VariantDepth).ThenBy(x => x).ToList();
        foreach (string path in paths)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponent<Tile>() == null) { continue; }
            rooms++;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // ProBuilder rebuilds its meshes on load; make sure they exist before measuring
                foreach (ProBuilderMesh pb in root.GetComponentsInChildren<ProBuilderMesh>(true))
                {
                    MeshFilter mf = pb.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh == null) { pb.ToMesh(); pb.Refresh(); }
                }
                bool changed = false;
                var done = new HashSet<(ProBuilderMesh, Vector3Int)>();
                foreach (Doorway d in root.GetComponentsInChildren<Doorway>(true))
                {
                    string blocked = OpeningBlockers(root, d);
                    bool walledOff = false;
                    if (blocked.Length > 0)
                    {
                        blockedCount++;
                        Vector3 lp = root.transform.InverseTransformPoint(d.transform.position);
                        log.AppendLine($"{path} / {d.name} at ({lp.x:0.00}, {lp.y:0.00}, {lp.z:0.00}): opening blocked by {blocked}");
                        // A full wall across the opening: a floor fill would only let enemies path where the player can't walk
                        walledOff = blocked.Contains("(9/9 rays)");
                    }
                    string result = Check(root, d, fix && !walledOff, done, out bool gap, out bool didFix);
                    if (walledOff && gap) { result += " (not filled: the opening is walled off)"; }
                    if (!gap) { continue; }
                    gaps++;
                    if (didFix) { fixedCount++; changed = true; }
                    log.AppendLine($"{path} / {d.name}: {result}");
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); }
            }
            catch (System.Exception e) { log.AppendLine($"{path}: ERROR {e.Message}"); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        log.AppendLine($"{rooms} rooms, {gaps} doorway(s) with a floor gap" + (fix ? $", {fixedCount} fixed" : "") + $", {blockedCount} with something solid in the opening");
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, log.ToString());
        Debug.Log("[Doorway floors] " + log);
    }

    private static string Check(GameObject root, Doorway d, bool fix, HashSet<(ProBuilderMesh, Vector3Int)> done, out bool gap, out bool didFix)
    {
        gap = false;
        didFix = false;
        Vector3 f = d.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.5f) { return "not level"; }
        f.Normalize();
        Vector3 p = d.transform.position;

        // Meshes on the NavMesh's layers (not the doorway's own objects) that reach the doorway's floor height
        var meshes = new List<MeshFilter>();
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.transform.IsChildOf(d.transform) || ((BakedLayers >> r.gameObject.layer) & 1) == 0) { continue; }
            MeshFilter mf = r.GetComponent<MeshFilter>();
            Bounds b = r.bounds;
            if (mf == null || mf.sharedMesh == null || b.min.y > p.y + 0.15f || b.max.y < p.y - 0.15f) { continue; }
            meshes.Add(mf);
        }
        // The mesh with a level surface at floor height right under q (null = a hole)
        MeshFilter FloorAt(Vector3 q, out float y, out int sub)
        {
            foreach (MeshFilter mf in meshes)
            {
                if (Contains2D(mf.GetComponent<MeshRenderer>().bounds, q) && HasFloor(mf, q, p.y, out y, out sub)) { return mf; }
            }
            y = 0f;
            sub = 0;
            return null;
        }

        if (FloorAt(p - f * 0.05f, out _, out _) != null && FloorAt(p - f * 0.15f, out _, out _) != null) { return "ok"; }
        // Step in from the doorway plane to where the floor starts
        MeshFilter inner = null;
        float g = 0f, top = p.y;
        int subMesh = 0;
        for (int k = 1; k <= Mathf.RoundToInt(MaxGap * 100f); k++)
        {
            inner = FloorAt(p - f * (k * 0.01f), out top, out subMesh);
            if (inner != null) { g = k * 0.01f; break; }
        }
        if (inner == null) { return $"no floor within {MaxGap} m inside (not a plain floor gap)"; }
        if (g < MinGap) { return "ok"; }
        gap = true;
        string what = $"'{inner.name}' stops {g:0.00} m short of the doorway";
        if (!fix) { return what; }

        // A thin slab of the same floor, flush with it, from its edge out to the doorway plane (under the door wall's opening)
        float width = (d.Socket != null && d.Socket.Size.x > 0.3f ? d.Socket.Size.x : 1f) + 0.3f;
        const float thick = 0.18f;
        Vector3 side = new Vector3(Mathf.Abs(f.z), 0f, Mathf.Abs(f.x));
        Vector3 size = new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z)) * g + side * width + Vector3.up * thick;
        ProBuilderMesh fill = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        GameObject go = fill.gameObject;
        go.name = "Doorway Floor Fill";
        go.transform.SetParent(inner.transform.parent != null ? inner.transform.parent : root.transform, true);
        go.transform.SetPositionAndRotation(p - f * (g * 0.5f) + Vector3.up * (top - p.y - thick * 0.5f), Quaternion.identity);
        Material[] mats = inner.GetComponent<MeshRenderer>().sharedMaterials;
        fill.GetComponent<MeshRenderer>().sharedMaterial = mats.Length > 0 ? mats[Mathf.Clamp(subMesh, 0, mats.Length - 1)] : null;
        fill.ToMesh();
        fill.Refresh();
        go.AddComponent<BoxCollider>();
        go.layer = inner.gameObject.layer;
        try { go.tag = inner.gameObject.tag; } catch { }
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(inner.gameObject));
        didFix = true;
        return what + $": filled ({g:0.00} x {width:0.00} m, top {top - p.y:+0.00;-0.00}, material {fill.GetComponent<MeshRenderer>().sharedMaterial?.name})";
    }

    // Room geometry (not the doorway's own blocker/door) that crosses the door opening on the room's side of the plane:
    // rays along the doorway's forward through the opening, against active meshes on the NavMesh layers and box colliders
    private static string OpeningBlockers(GameObject root, Doorway d)
    {
        Vector3 f = d.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.5f) { return ""; }
        f.Normalize();
        Vector3 p = d.transform.position, side = Vector3.Cross(Vector3.up, f);
        float half = (d.Socket != null && d.Socket.Size.x > 0.3f ? d.Socket.Size.x : 1f) * 0.5f - 0.2f;
        const float back = 0.8f, len = 0.85f; // from 0.8 m inside the room to 0.05 m past the plane
        var rays = new List<Vector3>();
        foreach (float s in new[] { -half, 0f, half })
        {
            foreach (float h in new[] { 0.3f, 0.9f, 1.4f }) { rays.Add(p - f * back + side * s + Vector3.up * h); }
        }
        // What DunGen switches when this doorway is used (its blockers go off): not part of the room's fixed geometry
        bool Toggled(Transform t)
        {
            if (t.IsChildOf(d.transform)) { return true; }
            foreach (GameObject g in d.BlockerSceneObjects) { if (g != null && t.IsChildOf(g.transform)) { return true; } }
            foreach (GameObject g in d.ConnectorSceneObjects) { if (g != null && t.IsChildOf(g.transform)) { return true; } }
            return false;
        }
        // Where an object sits relative to the doorway: out (along forward, negative = inside the room), side, height
        string Where(Component c, Bounds wb)
        {
            float o0 = float.MaxValue, o1 = float.MinValue, s0 = float.MaxValue, s1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 q = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) - p;
                float o = Vector3.Dot(q, f), sd = Vector3.Dot(q, side);
                o0 = Mathf.Min(o0, o); o1 = Mathf.Max(o1, o); s0 = Mathf.Min(s0, sd); s1 = Mathf.Max(s1, sd);
            }
            string path = c.transform.name;
            for (Transform t = c.transform.parent; t != null && t != root.transform; t = t.parent) { path = t.name + "/" + path; }
            return $"'{path}' out {o0:0.00}..{o1:0.00} side {s0:0.00}..{s1:0.00} y {wb.min.y - p.y:0.00}..{wb.max.y - p.y:0.00}";
        }
        var found = new SortedDictionary<string, int>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            MeshRenderer r = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || r == null || !r.enabled || Toggled(mf.transform)
                || ((BakedLayers >> mf.gameObject.layer) & 1) == 0) { continue; }
            Bounds b = r.bounds;
            b.Expand(0.05f);
            int n = 0;
            Mesh m = mf.sharedMesh;
            Vector3[] v = m.vertices;
            int[] tri = m.triangles;
            Matrix4x4 w = mf.transform.localToWorldMatrix;
            foreach (Vector3 o in rays)
            {
                if (!b.IntersectRay(new Ray(o, f), out float enter) || enter > len) { continue; }
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    if (RayTri(o, f, w.MultiplyPoint3x4(v[tri[i]]), w.MultiplyPoint3x4(v[tri[i + 1]]), w.MultiplyPoint3x4(v[tri[i + 2]]), out float t) && t <= len)
                    {
                        n++;
                        break;
                    }
                }
            }
            if (n > 0) { found["mesh " + Where(mf, r.bounds)] = n; }
        }
        foreach (BoxCollider bc in root.GetComponentsInChildren<BoxCollider>(false))
        {
            if (!bc.enabled || bc.isTrigger || Toggled(bc.transform)) { continue; }
            Matrix4x4 inv = bc.transform.worldToLocalMatrix;
            var box = new Bounds(bc.center, bc.size);
            int n = 0;
            foreach (Vector3 o in rays)
            {
                Vector3 lo = inv.MultiplyPoint3x4(o), lend = inv.MultiplyPoint3x4(o + f * len);
                Vector3 ld = lend - lo;
                if (ld.sqrMagnitude < 1e-8f) { continue; }
                if (box.Contains(lo) || (box.IntersectRay(new Ray(lo, ld.normalized), out float e) && e <= ld.magnitude)) { n++; }
            }
            if (n > 0) { found[$"collider [{LayerMask.LayerToName(bc.gameObject.layer)}] " + Where(bc, bc.bounds)] = n; }
        }
        return string.Join(", ", found.Select(kv => $"{kv.Key} ({kv.Value}/{rays.Count} rays)"));
    }

    private static bool RayTri(Vector3 o, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        t = 0f;
        Vector3 e1 = b - a, e2 = c - a, pv = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, pv);
        if (Mathf.Abs(det) < 1e-8f) { return false; }
        float inv = 1f / det;
        Vector3 tv = o - a;
        float u = Vector3.Dot(tv, pv) * inv;
        if (u < 0f || u > 1f) { return false; }
        Vector3 qv = Vector3.Cross(tv, e1);
        float vv = Vector3.Dot(dir, qv) * inv;
        if (vv < 0f || u + vv > 1f) { return false; }
        t = Vector3.Dot(e2, qv) * inv;
        return t >= 0f;
    }

    private static int VariantDepth(string path)
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        int depth = 0;
        while (go != null && depth < 10 && PrefabUtility.GetPrefabAssetType(go) == PrefabAssetType.Variant)
        {
            go = PrefabUtility.GetCorrespondingObjectFromSource(go);
            depth++;
        }
        return depth;
    }

    private const int BakedLayers = 1472; // Player, Enemy, Obstacle, Destructable (the game's NavMesh surfaces)

    // A level triangle of the mesh lies under q within 0.15 m of the floor height (the top one: its height and submesh)
    private static bool HasFloor(MeshFilter mf, Vector3 q, float floorY, out float top, out int subMesh)
    {
        top = float.MinValue;
        subMesh = 0;
        Mesh m = mf.sharedMesh;
        Matrix4x4 w = mf.transform.localToWorldMatrix;
        Vector3[] v = m.vertices;
        for (int s = 0; s < m.subMeshCount; s++)
        {
            if (HasFloor(m.GetTriangles(s), v, w, q, floorY, out float y) && y > top) { top = y; subMesh = s; }
        }
        return top > float.MinValue;
    }

    private static bool HasFloor(int[] tri, Vector3[] v, Matrix4x4 w, Vector3 q, float floorY, out float top)
    {
        top = float.MinValue;
        for (int i = 0; i + 2 < tri.Length; i += 3)
        {
            Vector3 a = w.MultiplyPoint3x4(v[tri[i]]), b = w.MultiplyPoint3x4(v[tri[i + 1]]), c = w.MultiplyPoint3x4(v[tri[i + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            // Upward faces only: a slab's underside would put the fill a slab-thickness below the walkable top
            if (n.sqrMagnitude < 1e-10f || n.normalized.y < 0.7f) { continue; }
            // Barycentric test in XZ
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-8f) { continue; }
            float l1 = ((b.z - c.z) * (q.x - c.x) + (c.x - b.x) * (q.z - c.z)) / d;
            float l2 = ((c.z - a.z) * (q.x - c.x) + (a.x - c.x) * (q.z - c.z)) / d;
            float l3 = 1f - l1 - l2;
            if (l1 < -0.001f || l2 < -0.001f || l3 < -0.001f) { continue; }
            float y = l1 * a.y + l2 * b.y + l3 * c.y;
            if (Mathf.Abs(y - floorY) <= 0.15f && y > top) { top = y; } // a level top face at floor height
        }
        return top > float.MinValue;
    }

    private static bool Contains2D(Bounds b, Vector3 q) =>
        q.x >= b.min.x - 0.01f && q.x <= b.max.x + 0.01f && q.z >= b.min.z - 0.01f && q.z <= b.max.z + 0.01f;
}
