using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class ParkTextureSettings : AssetPostprocessor
{
    public static bool Configure(TextureImporter importer, string path)
    {
        if (!path.StartsWith("Assets/Park/Textures/", StringComparison.Ordinal))
            return false;
        string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        bool normal = name.Contains("_normal") || name.Contains("_nor_gl");
        bool scalar = name.EndsWith("_roughness", StringComparison.Ordinal);
        var desiredType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        bool srgb = !normal && !scalar;
        int maxSize = 2048;
        bool changed = importer.textureType != desiredType || importer.sRGBTexture != srgb ||
            importer.anisoLevel != 4 || !importer.mipmapEnabled || importer.maxTextureSize != maxSize ||
            importer.filterMode != FilterMode.Trilinear || importer.npotScale != TextureImporterNPOTScale.None;
        if (changed)
        {
            importer.textureType = desiredType;
            importer.sRGBTexture = srgb;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = maxSize;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
        return changed;
    }
    void OnPreprocessTexture()
    {
        Configure((TextureImporter)assetImporter, assetPath);
    }
}

public static class ParkMaterials
{
    [Serializable] class MaterialList { public Entry[] items; }
    [Serializable] class Entry
    {
        public string name, id, albedo, normal, roughMap;
        public float[] color;
        public float metal, rough, alpha, transmit, sx, sy, normalStrength;
        public bool world, foliage;
    }
    const string Folder = "Assets/Park/Materials";
    const string StandardName = "Standard";
    static Texture2D Texture(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string path = "Assets/Park/Textures/" + file;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!texture) throw new FileNotFoundException("Blender surface map was not imported: " + path);
        return texture;
    }
    static Material NewOrUpdate(string fileName, string label, Shader shader)
    {
        string path = Folder + "/" + fileName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(shader) {name = label};
            AssetDatabase.CreateAsset(mat, path);
        }
        else mat.shader = shader;
        mat.name = label;
        mat.enableInstancing = true;
        return mat;
    }
    public static Dictionary<string, Material> Build()
    {
        var result = new Dictionary<string, Material>(StringComparer.Ordinal);
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Conversion"));
        var catalog = JsonUtility.FromJson<MaterialList>(File.ReadAllText(Path.Combine(directory, "materials.json")));
        if (catalog == null || catalog.items == null || catalog.items.Length == 0)
            throw new InvalidDataException("Park material catalog is empty.");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Park", "Materials");
        var standard = Shader.Find(StandardName);
        var world = Shader.Find("Honey Locust Park/Metre Mapped Surface");
        if (!standard || !world || ShaderUtil.ShaderHasError(world))
            throw new InvalidOperationException("Park surface shaders unavailable or failed to compile.");
        var allTextures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in catalog.items)
            foreach (var f in new []{ e.albedo, e.normal, e.roughMap })
                if (!string.IsNullOrEmpty(f)) allTextures.Add(f);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var f in allTextures)
            {
                var path = "Assets/Park/Textures/" + f;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && ParkTextureSettings.Configure(importer,path)) importer.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        foreach (var e in catalog.items)
        {
            var mat = NewOrUpdate(e.id, e.name, e.world ? world : standard);
            var rgb = e.color;
            var tint = new Color(rgb[0],rgb[1],rgb[2],1).gamma;
            tint.a = e.alpha;
            var normal = Texture(e.normal);
            var albedo = Texture(e.albedo);
            mat.SetColor("_Color", tint);
            mat.SetTexture("_MainTex",albedo);
            mat.SetFloat("_Metallic",e.metal);
            mat.SetTexture("_BumpMap",normal);
            mat.SetFloat("_BumpScale",e.normalStrength);
            if (e.world)
            {
                mat.SetVector("_MetreScale",new Vector4(e.sx,e.sy,0,0));
                var rough = Texture(e.roughMap);
                mat.SetTexture("_RoughMap",rough);
                mat.SetFloat("_Roughness",rough ? 1f : e.rough);
                mat.SetFloat("_Cull",e.foliage ? (int)CullMode.Off : (int)CullMode.Back);
                mat.doubleSidedGI = e.foliage;
            }
            else
            {
                mat.SetFloat("_Glossiness", 1f-e.rough);
                if (normal) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
                // A frosted bollard diffuser is a solid lens. The large laminated canopy is transmissive.
                bool glass = e.transmit > .4f || e.alpha < .99f;
                if (glass)
                {
                    tint.a = Mathf.Min(e.alpha, Mathf.Clamp(1f-e.transmit, .24f,.82f));
                    mat.SetColor("_Color",tint);
                    mat.SetFloat("_Mode",3);
                    mat.SetOverrideTag("RenderType","Transparent");
                    mat.SetInt("_SrcBlend",(int)BlendMode.One);
                    mat.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite",0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue=(int)RenderQueue.Transparent;
                }
            }
            EditorUtility.SetDirty(mat);
            result.Add(e.name,mat);
        }
        var fallback = NewOrUpdate("Unassigned", "Unassigned surface", standard);
        fallback.color = new Color(.48f,.48f,.46f);
        result[""] = fallback;
        AssetDatabase.SaveAssets();
        Debug.Log($"Park material import: {catalog.items.Length} Blender surfaces, {allTextures.Count} PBR maps");
        return result;
    }
}
