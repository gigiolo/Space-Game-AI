using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PhotorealisticStar))]
public class PhotorealisticStarEditor : Editor
{
    public override void OnInspectorGUI()
    {
        PhotorealisticStar star = (PhotorealisticStar)target;

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(star);
            star.ApplySpectralType(star.SpectralType);
            star.ApplyPerformancePreset(star.PerformancePreset);
            star.ApplyAllMaterialProperties();
        }

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("STRUMENTI DI ANTEPRIMA TELECAMERA", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("🔍 Vista Ravvicinata (Superficie 0.1m)"))
        {
            PreviewCameraDistance(star, 0.15f, true);
        }
        if (GUILayout.Button("🔭 Vista Media (3.0m)"))
        {
            PreviewCameraDistance(star, 3.0f, false);
        }
        if (GUILayout.Button("🌌 Vista Globale (30.0m)"))
        {
            PreviewCameraDistance(star, 30.0f, false);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        if (GUILayout.Button("⚡ Rigenera Prefab e Asset Stella", GUILayout.Height(30)))
        {
            PhotorealisticStarSetupTool.BuildAllStarAssets(true);
        }
    }

    private void PreviewCameraDistance(PhotorealisticStar star, float distanceOffset, bool focusSurface)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0)
        {
            view = (SceneView)SceneView.sceneViews[0];
        }

        if (view != null)
        {
            float worldRadius = star.StarRadius * star.transform.lossyScale.x;
            Vector3 camDir = (view.camera.transform.position - star.transform.position).normalized;
            if (camDir.sqrMagnitude < 0.001f) camDir = Vector3.forward;

            if (focusSurface)
            {
                // Ispezione ravvicinata: il pivot della vista viene centrato sulla superficie esterna della stella,
                // posizionando la telecamera esattamente alla distanza richiesta (es. 0.15m) con orientamento radente/perpendicolare.
                Vector3 surfacePoint = star.transform.position + camDir * worldRadius;
                view.LookAt(surfacePoint, Quaternion.LookRotation(-camDir), distanceOffset);
            }
            else
            {
                // Inquadratura globale/media: centrata sull'origine della stella
                float totalDist = worldRadius + distanceOffset;
                view.LookAt(star.transform.position, Quaternion.LookRotation(-camDir), totalDist);
            }
            view.Repaint();
        }
    }
}
