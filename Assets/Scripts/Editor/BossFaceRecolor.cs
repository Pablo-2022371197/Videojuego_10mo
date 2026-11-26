#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Restaura la capucha al albedo original y pinta solo el cuello (piel del hueco del casco)
/// de un negro rojizo. Un submesh extra, sin humo ni luces.
/// Menú: Tools → Boss → Darken Immortal Demonic Neck.
/// </summary>
public static class BossFaceRecolor
{
    const string GlbPath = "Assets/personajes/jefe/immortal_demonic_-_hots.glb";
    const string PrefabPath = "Assets/Prefabs/Enemies/ImmortalDemonic.prefab";
    const string MeshPath = "Assets/personajes/jefe/ImmortalDemonic_Mesh.asset";
    const string NeckMaterialPath = "Assets/personajes/jefe/ImmortalDemonicNeck.mat";
    const string BossObjectName = "ImmortalDemonic";

    [MenuItem("Tools/Boss/Darken Immortal Demonic Neck")]
    public static void RecolorFromMenu() => Recolor();

    /// <summary>
    /// Parte el mesh original del GLB: capucha/cuerpo intactos, cuello en submesh oscuro.
    /// </summary>
    public static void Recolor()
    {
        var glb = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        if (glb == null)
        {
            Debug.LogError("BossFaceRecolor: falta " + GlbPath);
            return;
        }

        var glbSmr = glb.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var live = FindLiveRenderer();
        if (glbSmr == null || glbSmr.sharedMesh == null || live == null)
        {
            Debug.LogError("BossFaceRecolor: no hay renderer del jefe.");
            return;
        }

        var split = SplitNeckMesh(live, glbSmr.sharedMesh);
        if (split == null)
            return;

        SaveMesh(split);
        var neckMat = CreateNeckMaterial();
        AssignToPrefabAndScene(
            AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath),
            glbSmr.sharedMaterial,
            neckMat);
        DeleteLeftovers();
        Debug.Log("BossFaceRecolor: capucha original, cuello en " + NeckMaterialPath);
    }

    static SkinnedMeshRenderer FindLiveRenderer()
    {
        var live = GameObject.Find(BossObjectName);
        if (live != null)
        {
            var smr = live.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
                return smr;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        return prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
    }

    static Mesh SplitNeckMesh(SkinnedMeshRenderer live, Mesh original)
    {
        var savedMesh = live.sharedMesh;
        var savedMats = live.sharedMaterials;
        var baked = new Mesh();
        try
        {
            live.sharedMesh = original;
            live.BakeMesh(baked, true);
        }
        finally
        {
            live.sharedMesh = savedMesh;
            live.sharedMaterials = savedMats;
        }

        var neckBone = IndexOfBone(live, "Neck");
        var torsoBone = IndexOfBone(live, "Torso");
        var headBone = IndexOfBone(live, "Head");
        if (neckBone < 0 || torsoBone < 0 || headBone < 0)
        {
            Debug.LogError("BossFaceRecolor: faltan huesos Neck/Torso/Head.");
            Object.DestroyImmediate(baked);
            return null;
        }

        var uvs = original.uv;
        var bones = original.boneWeights;
        var tris = original.triangles;
        var bakedVerts = baked.vertices;
        var neckPos = live.bones[neckBone].position;
        var headPos = live.bones[headBone].position;
        var body = new List<int>(tris.Length);
        var neck = new List<int>(256);

        for (var t = 0; t < tris.Length; t += 3)
        {
            var ia = tris[t];
            var ib = tris[t + 1];
            var ic = tris[t + 2];
            if (IsNeckTriangle(live, bakedVerts, uvs, bones, ia, ib, ic, neckBone, torsoBone, neckPos, headPos))
            {
                neck.Add(ia);
                neck.Add(ib);
                neck.Add(ic);
            }
            else
            {
                body.Add(ia);
                body.Add(ib);
                body.Add(ic);
            }
        }

        Object.DestroyImmediate(baked);
        if (neck.Count < 9)
        {
            Debug.LogError("BossFaceRecolor: casi no hay triángulos de cuello (" + neck.Count / 3 + ").");
            return null;
        }

        var mesh = Object.Instantiate(original);
        mesh.name = "ImmortalDemonic_Mesh";
        mesh.subMeshCount = 2;
        mesh.SetTriangles(body, 0, true);
        mesh.SetTriangles(neck, 1, true);
        Debug.Log("BossFaceRecolor: cuello=" + neck.Count / 3 + " tris, resto=" + body.Count / 3 + " tris.");
        return mesh;
    }

    static bool IsNeckTriangle(
        SkinnedMeshRenderer live,
        Vector3[] bakedVerts,
        Vector2[] uvs,
        BoneWeight[] bones,
        int ia, int ib, int ic,
        int neckBone, int torsoBone, Vector3 neckPos, Vector3 headPos)
    {
        var skinCount = (IsSkinUv(uvs[ia]) ? 1 : 0) + (IsSkinUv(uvs[ib]) ? 1 : 0) + (IsSkinUv(uvs[ic]) ? 1 : 0);
        if (skinCount < 2)
            return false;

        var wa = live.transform.TransformPoint(bakedVerts[ia]);
        var wb = live.transform.TransformPoint(bakedVerts[ib]);
        var wc = live.transform.TransformPoint(bakedVerts[ic]);
        var centroid = (wa + wb + wc) / 3f;
        var rel = centroid - neckPos;
        var relH = centroid - headPos;

        var inHoodVoid = Mathf.Abs(relH.x) < 0.20f
            && relH.y > -0.28f && relH.y < 0.14f
            && relH.z < -0.02f && relH.z > -0.38f;
        var inThroat = Mathf.Abs(rel.x) < 0.18f
            && rel.y > -0.36f && rel.y < 0.16f
            && rel.z < 0.06f && rel.z > -0.34f;
        if (!inHoodVoid && !inThroat)
            return false;

        var weight = (TorsoNeckWeight(bones[ia], neckBone, torsoBone)
            + TorsoNeckWeight(bones[ib], neckBone, torsoBone)
            + TorsoNeckWeight(bones[ic], neckBone, torsoBone)) / 3f;
        if (weight < 0.3f)
            return false;

        var normal = Vector3.Cross(wb - wa, wc - wa).normalized;
        var facesUpIntoHood = Vector3.Dot(normal, Vector3.up) > 0.08f;
        var facesPlayer = Vector3.Dot(normal, Vector3.back) > 0.12f;
        return inHoodVoid || facesUpIntoHood || facesPlayer;
    }

    static bool IsSkinUv(Vector2 uv)
    {
        var u = uv.x - Mathf.Floor(uv.x);
        var v = uv.y - Mathf.Floor(uv.y);
        return u > 0.52f && v > 0.55f;
    }

    static float TorsoNeckWeight(BoneWeight weight, int neckBone, int torsoBone)
    {
        var w = 0f;
        if (weight.boneIndex0 == neckBone || weight.boneIndex0 == torsoBone) w += weight.weight0;
        if (weight.boneIndex1 == neckBone || weight.boneIndex1 == torsoBone) w += weight.weight1;
        if (weight.boneIndex2 == neckBone || weight.boneIndex2 == torsoBone) w += weight.weight2;
        if (weight.boneIndex3 == neckBone || weight.boneIndex3 == torsoBone) w += weight.weight3;
        return w;
    }

    static int IndexOfBone(SkinnedMeshRenderer smr, string fragment)
    {
        for (var i = 0; i < smr.bones.Length; i++)
        {
            if (smr.bones[i] != null && smr.bones[i].name.Contains(fragment))
                return i;
        }

        return -1;
    }

    static void SaveMesh(Mesh mesh)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }
        else
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MeshPath);
    }

    static Material CreateNeckMaterial()
    {
        // Unlit: Lit + luces de escena aclaraban el rojo hasta verse carne.
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(NeckMaterialPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, NeckMaterialPath);
        }
        else
        {
            mat.shader = shader;
        }

        var color = new Color(0.006f, 0.0012f, 0.001f, 1f);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", null);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", 0f);
        if (mat.HasProperty("_SpecularHighlights"))
            mat.SetFloat("_SpecularHighlights", 0f);
        if (mat.HasProperty("_EnvironmentReflections"))
            mat.SetFloat("_EnvironmentReflections", 0f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.DisableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static void AssignToPrefabAndScene(Mesh mesh, Material body, Material neck)
    {
        var materials = new[] { body, neck };
        var prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var smr = prefabRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
            {
                smr.sharedMesh = mesh;
                smr.sharedMaterials = materials;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        var live = GameObject.Find(BossObjectName);
        if (live == null)
            return;

        var liveSmr = live.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (liveSmr == null)
            return;

        liveSmr.sharedMesh = mesh;
        liveSmr.sharedMaterials = materials;
        EditorUtility.SetDirty(liveSmr);
        if (live.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(live.scene);
    }

    static void DeleteLeftovers()
    {
        string[] leftovers =
        {
            "Assets/personajes/jefe/ImmortalDemonicFace.mat",
            "Assets/personajes/jefe/ImmortalDemonic.mat",
            "Assets/personajes/jefe/immortal_demonic_albedo.png",
            "Assets/personajes/jefe/immortal_demonic_face_albedo.png",
            "Assets/personajes/jefe/_face_crop.png",
            "Assets/personajes/jefe/_visor_preview.png"
        };

        foreach (var path in leftovers)
        {
            if (!File.Exists(path))
                continue;
            File.Delete(path);
            var meta = path + ".meta";
            if (File.Exists(meta))
                File.Delete(meta);
        }

        AssetDatabase.Refresh();
    }
}
#endif
