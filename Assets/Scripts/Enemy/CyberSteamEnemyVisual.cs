using UnityEngine;

public class CyberSteamEnemyVisual : MonoBehaviour
{
    const string RigName = "Cyber-Steam Mutation Rig";

    static Material infectedMetal;
    static Material redEmission;
    static Material cyanEmission;
    static Material brass;

    public static CyberSteamEnemyVisual Ensure(GameObject target)
    {
        if (target == null)
            return null;

        CyberSteamEnemyVisual visual = target.GetComponent<CyberSteamEnemyVisual>();
        if (visual == null)
            visual = target.AddComponent<CyberSteamEnemyVisual>();

        visual.BuildIfNeeded();
        return visual;
    }

    private void Start()
    {
        BuildIfNeeded();
    }

    private void BuildIfNeeded()
    {
        if (transform.Find(RigName) != null)
            return;

        EnsureMaterials();

        Transform rig = new GameObject(RigName).transform;
        rig.SetParent(transform, false);
        rig.localPosition = Vector3.zero;
        rig.localRotation = Quaternion.identity;

        CreatePrimitive("Red Cyber Visor", rig, PrimitiveType.Cube, new Vector3(0f, 1.62f, 0.23f), new Vector3(0.42f, 0.08f, 0.08f), redEmission);
        CreatePrimitive("Metal Jaw Clamp", rig, PrimitiveType.Cube, new Vector3(0f, 1.42f, 0.24f), new Vector3(0.34f, 0.09f, 0.08f), infectedMetal);
        CreatePrimitive("Spine Battery Tank", rig, PrimitiveType.Cylinder, new Vector3(0f, 1.08f, -0.28f), new Vector3(0.18f, 0.48f, 0.18f), brass, Quaternion.Euler(0f, 0f, 90f));
        CreatePrimitive("Chest Cyan Infection Core", rig, PrimitiveType.Cube, new Vector3(0f, 1.18f, 0.28f), new Vector3(0.2f, 0.26f, 0.05f), cyanEmission);
        CreatePrimitive("Left Shoulder Armor", rig, PrimitiveType.Cube, new Vector3(-0.33f, 1.32f, 0f), new Vector3(0.18f, 0.12f, 0.32f), infectedMetal, Quaternion.Euler(0f, 0f, -18f));
        CreatePrimitive("Right Shoulder Armor", rig, PrimitiveType.Cube, new Vector3(0.33f, 1.32f, 0f), new Vector3(0.18f, 0.12f, 0.32f), infectedMetal, Quaternion.Euler(0f, 0f, 18f));
        CreatePrimitive("Left Arm Cable", rig, PrimitiveType.Cylinder, new Vector3(-0.43f, 1.02f, -0.02f), new Vector3(0.035f, 0.38f, 0.035f), cyanEmission, Quaternion.Euler(18f, 0f, 0f));
        CreatePrimitive("Right Arm Cable", rig, PrimitiveType.Cylinder, new Vector3(0.43f, 1.02f, -0.02f), new Vector3(0.035f, 0.38f, 0.035f), redEmission, Quaternion.Euler(-18f, 0f, 0f));
    }

    static void EnsureMaterials()
    {
        infectedMetal ??= CreateMaterial("Runtime Infected Dark Metal", new Color(0.025f, 0.028f, 0.035f), 0.75f, 0.45f, Color.black);
        redEmission ??= CreateMaterial("Runtime Zombie Red Emission", new Color(1f, 0.02f, 0.0f), 0f, 0.85f, new Color(3f, 0.01f, 0.0f));
        cyanEmission ??= CreateMaterial("Runtime Zombie Cyan Emission", new Color(0f, 0.85f, 1f), 0f, 0.85f, new Color(0f, 1.9f, 2.8f));
        brass ??= CreateMaterial("Runtime Zombie Brass", new Color(0.82f, 0.52f, 0.2f), 0.7f, 0.35f, Color.black);
    }

    static Material CreateMaterial(string materialName, Color color, float metallic, float smoothness, Color emission)
    {
        Material material = new Material(Shader.Find("Standard"));
        material.name = materialName;
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", smoothness);
        material.SetColor("_EmissionColor", emission);

        if (emission.maxColorComponent > 0.01f)
            material.EnableKeyword("_EMISSION");

        return material;
    }

    static GameObject CreatePrimitive(string objectName, Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
    {
        return CreatePrimitive(objectName, parent, type, localPosition, localScale, material, Quaternion.identity);
    }

    static GameObject CreatePrimitive(string objectName, Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material, Quaternion localRotation)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = objectName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        obj.transform.localRotation = localRotation;
        obj.transform.localScale = localScale;

        if (obj.TryGetComponent(out Renderer renderer))
            renderer.sharedMaterial = material;

        Collider collider = obj.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        return obj;
    }
}
