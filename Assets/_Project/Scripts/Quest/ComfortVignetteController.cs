namespace TransformerXR;

using UnityEngine;

public sealed class ComfortVignetteController : MonoBehaviour
{
    [SerializeField] private bool _enableOnStart = true;
    [SerializeField] private float _vignetteDistance = 0.35f;
    [SerializeField] private float _vignetteScale = 0.5f;

    private GameObject _vignetteObject;
    private MeshRenderer _meshRenderer;
    private bool _isActive = true;

    public bool IsVignetteActive => _isActive;

    private void Awake()
    {
        CreateVignetteVisual();
        SetVignetteActive(_enableOnStart);
    }

    public void ToggleVignette()
    {
        SetVignetteActive(!_isActive);
    }

    public void SetVignetteActive(bool active)
    {
        _isActive = active;
        if (_vignetteObject != null)
        {
            _vignetteObject.SetActive(_isActive);
        }
        Debug.Log($"[ComfortVignetteController] Vignette active: {_isActive}");
    }

    private void CreateVignetteVisual()
    {
        var existing = transform.Find("VignetteMesh");
        if (existing != null)
        {
            _vignetteObject = existing.gameObject;
            _meshRenderer = _vignetteObject.GetComponent<MeshRenderer>();
            return;
        }

        _vignetteObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _vignetteObject.name = "VignetteMesh";
        _vignetteObject.transform.SetParent(transform, false);
        _vignetteObject.transform.localPosition = new Vector3(0f, 0f, _vignetteDistance);
        _vignetteObject.transform.localRotation = Quaternion.identity;
        _vignetteObject.transform.localScale = new Vector3(_vignetteScale, _vignetteScale, 1f);

        // Remove collider
        var collider = _vignetteObject.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        _meshRenderer = _vignetteObject.GetComponent<MeshRenderer>();
        _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _meshRenderer.receiveShadows = false;

        // Create procedural vignette texture (soft transparent circle center, black edge)
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false)
        {
            name = "VignetteTexture",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var colors = new Color[128 * 128];
        Vector2 center = new Vector2(64f, 64f);
        float radius = 56f;

        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                // 0 at center (transparent), 1 at edge (black)
                float t = Mathf.Clamp01((dist - radius * 0.5f) / (radius * 0.5f));
                float alpha = t * t * 0.85f; // Quadratic falloff up to 85% opacity
                colors[y * 128 + x] = new Color(0f, 0f, 0f, alpha);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();

        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
        var mat = new Material(shader)
        {
            name = "Vignette_Material"
        };
        mat.mainTexture = tex;

        // Enable transparency on URP Unlit
        mat.SetFloat("_Surface", 1); // Transparent
        mat.SetFloat("_Blend", 0);   // Alpha
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;

        _meshRenderer.sharedMaterial = mat;
    }
}
