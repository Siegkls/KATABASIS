using UnityEngine;
using UnityEditor;
using System.IO;

public static class KatLeverBuilder
{
    const string Base = "Assets/_Project/Art/Environment/Lever/";
    const string ResourcesDir = "Assets/_Project/Prefabs/Resources";
    [MenuItem("KATABASIS/Build Judgement Lever Prefab")]
    public static void Build()
    {
        Directory.CreateDirectory(ResourcesDir);
        Directory.CreateDirectory(Base + "Materials");
        AssetDatabase.Refresh();
        var root = new GameObject("Judgement Lever");
        var pivot = new GameObject("Lever pivot").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0,1.05f,0);
        pivot.localRotation = Quaternion.Euler(-35,0,0);
        try {
            foreach (var file in Directory.GetFiles(Base,"*.obj")) {
                string path = file.Replace('\\','/');
                string name = Path.GetFileNameWithoutExtension(path);
                string texture = name.Split('_')[1];
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!model) throw new System.Exception("Missing model: " + path);
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(model);
                obj.name = name;
                obj.transform.SetParent(name.StartsWith("Handle_") ? pivot : root.transform,false);
                string matPath = Base + "Materials/" + texture + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) {
                    var shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (!shader) shader = Shader.Find("Standard");
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat,matPath);
                }
                mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/"+texture+".png");
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", texture == "Carbon" ? .1f : .65f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.32f);
                EditorUtility.SetDirty(mat);
                foreach(var renderer in obj.GetComponentsInChildren<Renderer>()) {
                    var materials = renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++) materials[i]=mat;
                    renderer.sharedMaterials=materials;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root,ResourcesDir+"/KatJudgementLever.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("KATABASIS: Judgement lever prefab built.");
        } finally { Object.DestroyImmediate(root); }
    }
}
