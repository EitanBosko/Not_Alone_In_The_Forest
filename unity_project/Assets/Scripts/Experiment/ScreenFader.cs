using System.Collections;
using UnityEngine;

namespace NotAlone
{
    /// <summary>
    /// Fades the view to black. While fully dark the camera draws only the UI layer,
    /// so instructions stay readable and nothing of the scene can show through.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField, Tooltip("A quad just in front of the camera, using the Screen Fade material.")]
        MeshRenderer quad;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock block;
        int sceneMask;
        CameraClearFlags sceneClear;

        public bool IsDark { get; private set; }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            sceneMask = view.cullingMask;
            sceneClear = view.clearFlags;
            SetDark();
        }

        public void SetDark()
        {
            IsDark = true;
            quad.enabled = false;
            view.cullingMask = LayerMask.GetMask("UI");
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
        }

        public IEnumerator FadeIn(float seconds)
        {
            SetAlpha(1f);
            view.cullingMask = sceneMask;
            view.clearFlags = sceneClear;
            IsDark = false;
            yield return Fade(1f, 0f, seconds);
            quad.enabled = false;
        }

        public IEnumerator FadeOut(float seconds)
        {
            yield return Fade(0f, 1f, seconds);
            SetDark();
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            SetAlpha(to);
        }

        void SetAlpha(float alpha)
        {
            quad.enabled = true;
            block.SetColor(ColorId, new Color(0f, 0f, 0f, alpha));
            quad.SetPropertyBlock(block);
        }
    }
}
