using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Windows;

namespace Jamwitk.Materialmerger.Editor
{
    /// <summary>
    /// A small Unity EditorWindow utility that merges an object’s
    /// sub-mesh materials into a single material + texture atlas,
    /// while preserving tiling/offset and UV wrapping
    /// This is useful when you want to reduce draw calls or prepare
    /// meshes for export/optimization without losing how textures were originally mapped.
    /// </summary>
    /// <remarks>
    /// Packages require XmlDoc documentation for ALL Package APIs.
    /// https://docs.microsoft.com/en-us/dotnet/csharp/programming-guide/xmldoc/xml-documentation-comments
    /// </remarks>
    public class MaterialMerger : EditorWindow
    {
        [MenuItem("Tools/Merge Object Materials")]
        public static void ShowWindow()
        {
            GetWindow<MaterialMerger>("Material Merger");
        }

        private void OnGUI()
        {
            GUILayout.Label("Merge Materials", EditorStyles.boldLabel);
            GUILayout.Space(10);

            if (GUILayout.Button("Merge Materials"))
            {
                if (Selection.activeGameObject == null)
                {
                    Debug.LogError("No object selected!");
                    return;
                }
                MergeObjectMaterials(Selection.activeGameObject);
            }
        }

        private void MergeObjectMaterials(GameObject obj)
        {
            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            MeshFilter filter = obj.GetComponent<MeshFilter>();

            if (renderer == null || filter == null)
            {
                Debug.LogError("Object must have MeshRenderer and MeshFilter.");
                return;
            }

            Material[] mats = renderer.sharedMaterials;
            Mesh oldMesh = filter.sharedMesh;

            // 1. Prepare Textures and Tiling Data
            List<Texture2D> texturesToPack = new List<Texture2D>();
            List<Vector4> textureSTs = new List<Vector4>(); 

            foreach (var mat in mats)
            {
                texturesToPack.Add(GetTextureFromMaterial(mat));

                if (mat.HasProperty("_MainTex"))
                {
                    Vector2 scale = mat.mainTextureScale;
                    Vector2 offset = mat.mainTextureOffset;
                    textureSTs.Add(new Vector4(scale.x, scale.y, offset.x, offset.y));
                }
                else if (mat.HasProperty("_BaseMap")) // URP
                {
                    Vector2 scale = mat.GetTextureScale("_BaseMap");
                    Vector2 offset = mat.GetTextureOffset("_BaseMap");
                    textureSTs.Add(new Vector4(scale.x, scale.y, offset.x, offset.y));
                }
                else
                {
                    textureSTs.Add(new Vector4(1, 1, 0, 0)); 
                }
            }

            Texture2D atlas = new Texture2D(8192, 8192, TextureFormat.RGBA32, false);
        
            Rect[] rects = atlas.PackTextures(texturesToPack.ToArray(), 4, 8192);

            if (rects == null || rects.Length == 0)
            {
                Debug.LogError("Packing failed! Textures too big?");
                return;
            }

            Mesh newMesh = new Mesh();
            newMesh.name = obj.name + "_Merged";
            newMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            List<Vector3> newVerts = new List<Vector3>();
            List<Vector2> newUVs = new List<Vector2>();
            List<Vector3> newNormals = new List<Vector3>();
            List<int> newTris = new List<int>();

            int vertTracker = 0;

            for (int i = 0; i < oldMesh.subMeshCount; i++)
            {
                if (i >= rects.Length) break;

                int[] subMeshTris = oldMesh.GetTriangles(i);
                Vector3[] oldMeshVerts = oldMesh.vertices;
                Vector2[] oldMeshUVs = oldMesh.uv;
                Vector3[] oldMeshNorms = oldMesh.normals;
            
                Rect uvRect = rects[i];
                Vector4 st = textureSTs[i]; 
            
                for (int j = 0; j < subMeshTris.Length; j++)
                {
                    int originalIndex = subMeshTris[j];

                    newVerts.Add(oldMeshVerts[originalIndex]);

                    Vector2 originalUV = (oldMeshUVs.Length > originalIndex) ? oldMeshUVs[originalIndex] : Vector2.zero;
                
                    Vector2 tiledUV;
                    tiledUV.x = (originalUV.x * st.x) + st.z;
                    tiledUV.y = (originalUV.y * st.y) + st.w;

                    tiledUV.x = Mathf.Repeat(tiledUV.x, 1.0f);
                    tiledUV.y = Mathf.Repeat(tiledUV.y, 1.0f);

                    Vector2 remappedUV = new Vector2(
                        uvRect.x + (tiledUV.x * uvRect.width),
                        uvRect.y + (tiledUV.y * uvRect.height)
                    );
                    newUVs.Add(remappedUV);

                    if (oldMeshNorms.Length > originalIndex)
                        newNormals.Add(oldMeshNorms[originalIndex]);
                    else
                        newNormals.Add(Vector3.up);

                    newTris.Add(vertTracker);
                    vertTracker++;
                }
            }

            newMesh.vertices = newVerts.ToArray();
            newMesh.uv = newUVs.ToArray();
            newMesh.normals = newNormals.ToArray();
            newMesh.triangles = newTris.ToArray();
        
            newMesh.RecalculateBounds();
            newMesh.RecalculateTangents();

            string savePath = "Assets/MergedMaterials/";
            if (!Directory.Exists(savePath)) Directory.CreateDirectory(savePath);

            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string meshPath = $"{savePath}{obj.name}_{timestamp}_Mesh.asset";
            string texPath = $"{savePath}{obj.name}_{timestamp}_Atlas.png";
            string matPath = $"{savePath}{obj.name}_{timestamp}_Mat.mat";

            byte[] texBytes = atlas.EncodeToPNG();
            File.WriteAllBytes(texPath, texBytes);
            AssetDatabase.Refresh(); 

            Texture2D savedAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            AssetDatabase.CreateAsset(newMesh, meshPath);

            // Shader setup
            string shaderName = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline  ? "Universal Render Pipeline/Lit" : "Standard";
            Material newMat = new Material(Shader.Find(shaderName));
            if(newMat.HasProperty("_BaseMap")) newMat.SetTexture("_BaseMap", savedAtlas);
            else newMat.mainTexture = savedAtlas;

            AssetDatabase.CreateAsset(newMat, matPath);

            foreach(var t in texturesToPack) DestroyImmediate(t);
            DestroyImmediate(atlas);

            filter.sharedMesh = newMesh;
            renderer.sharedMaterials = new Material[] { newMat };

            Debug.Log($"<color=green>Success!</color> Merged with UV Tiling Fix applied.");
        }

        private Texture2D GetTextureFromMaterial(Material mat)
        {
            Texture source = mat.mainTexture;
            if (mat.HasProperty("_BaseMap")) source = mat.GetTexture("_BaseMap");

            if (source == null)
            {
                Color baseColor = Color.white;
                if (mat.HasProperty("_Color")) baseColor = mat.GetColor("_Color");
                else if (mat.HasProperty("_BaseColor")) baseColor = mat.GetColor("_BaseColor");

                Texture2D colorTex = new Texture2D(32, 32); 
                Color[] colors = new Color[32 * 32];
                for(int i=0; i<colors.Length; i++) colors[i] = baseColor;
                colorTex.SetPixels(colors);
                colorTex.Apply();
                return colorTex;
            }

            RenderTexture renderTex = RenderTexture.GetTemporary(
                source.width, 
                source.height, 
                0, 
                RenderTextureFormat.Default, 
                RenderTextureReadWrite.Linear);

            Graphics.Blit(source, renderTex);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = renderTex;
            Texture2D readableText = new Texture2D(source.width, source.height);
            readableText.ReadPixels(new Rect(0, 0, renderTex.width, renderTex.height), 0, 0);
            readableText.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTex);

            return readableText;
        }

    }
}