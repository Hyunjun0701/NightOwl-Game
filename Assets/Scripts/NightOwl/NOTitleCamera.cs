using System.Collections;
using UnityEngine;

namespace NightOwl
{
    // Slow cinematic orbit around the arena for the title screen, then a fly-in to the player's eyes.
    public class NOTitleCamera : MonoBehaviour
    {
        public static NOTitleCamera Instance { get; private set; }

        Camera cam;
        Transform camT;
        bool orbiting;
        float angle = 200f;

        void Awake()
        {
            Instance = this;
            var go = new GameObject("Title Camera");
            camT = go.transform;
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 760f;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            cam.allowHDR = true;
            cam.depth = 5;
            go.AddComponent<AudioListener>();
            var fx = go.AddComponent<NOPostFx>();
            fx.vignette = 1.6f;
            NOPixel.Attach(cam);
            cam.enabled = false;
        }

        public void Begin()
        {
            orbiting = true;
            cam.enabled = true;
            var listener = camT.GetComponent<AudioListener>();
            listener.enabled = true;
            NOGame.Instance.Player.SetCameraActive(false);
        }

        public void End()
        {
            orbiting = false;
            cam.enabled = false;
            camT.GetComponent<AudioListener>().enabled = false;
            NOGame.Instance.Player.SetCameraActive(true);
            NOPostFx.Instance = NOGame.Instance.Player.Cam.GetComponent<NOPostFx>();
        }

        void LateUpdate()
        {
            if (!orbiting) return;
            angle += NOTime.Delta * 3.5f;
            Vector3 core = NOGame.Instance.Arena.CorePosition;
            float rad = angle * Mathf.Deg2Rad;
            float radius = NOArena.IsCity ? 40f : 27f;
            Vector3 pos = core + new Vector3(Mathf.Cos(rad) * radius, (NOArena.IsCity ? 7f : -6f) + Mathf.Sin(NOTime.Now * 0.15f) * 1.5f, Mathf.Sin(rad) * radius);
            camT.position = pos;
            camT.rotation = Quaternion.LookRotation(core + Vector3.up * 2.5f - pos);
        }

        public IEnumerator FlyTo(Transform target, float duration)
        {
            orbiting = false;
            Vector3 startPos = camT.position;
            Quaternion startRot = camT.rotation;
            float startFov = cam.fieldOfView;
            float t = 0f;
            while (t < duration)
            {
                t += NOTime.Delta;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                camT.position = Vector3.Lerp(startPos, target.position, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 6f;
                camT.rotation = Quaternion.Slerp(startRot, target.rotation, k);
                cam.fieldOfView = Mathf.Lerp(startFov, NOSettings.Fov, k);
                yield return null;
            }
        }
    }
}
