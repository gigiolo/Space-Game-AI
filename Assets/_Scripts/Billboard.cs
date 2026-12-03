using UnityEngine;

[ExecuteAlways]
public class Billboard : MonoBehaviour
{
    private Camera _cachedCam;

    private void LateUpdate()
    {
        // 1. Cerca la camera principale o quella della Scene View se siamo nell'editor
        Camera targetCam = null;

#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
        {
            targetCam = UnityEditor.SceneView.lastActiveSceneView.camera;
        }
#endif
        if (targetCam == null)
        {
            if (_cachedCam == null || !_cachedCam.isActiveAndEnabled)
                _cachedCam = Camera.main;
            targetCam = _cachedCam;
        }

        if (targetCam != null)
        {
            // Orienta il GameObject in modo che la sua faccia Z+ (o XY) guardi direttamente la camera
            transform.rotation = targetCam.transform.rotation;
        }
    }
}
