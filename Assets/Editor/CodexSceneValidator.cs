using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using Object = UnityEngine.Object;

public static class CodexSceneValidator
{
    const string MainScenePath = "Assets/Flooded_Grounds/Scenes/Scene_A.unity";

    public static void ValidateMainScene()
    {
        ValidateScene(MainScenePath);
    }

    public static void RepairMainSceneMissingReferences()
    {
        RepairMissingReferences(MainScenePath);
    }

    public static void RepairMainSceneGameplayWiring()
    {
        RepairGameplayWiring(MainScenePath);
    }

    static void ValidateScene(string scenePath)
    {
        Debug.Log($"[CodexSceneValidator] Loading scene: {scenePath}");

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
            throw new InvalidOperationException($"Scene load failed: {scenePath}");

        List<string> issues = new List<string>();
        int gameObjectCount = 0;
        int componentCount = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
            ValidateGameObjectTree(root, issues, ref gameObjectCount, ref componentCount);

        ValidateSceneGameplayObjects(issues);

        Debug.Log($"[CodexSceneValidator] GameObjects: {gameObjectCount}, Components: {componentCount}");
        Debug.Log($"[CodexSceneValidator] Players: {Object.FindObjectsByType<Player>(FindObjectsInactive.Include).Length}");
        Debug.Log($"[CodexSceneValidator] MonsterSpawners: {Object.FindObjectsByType<MonsterSpawner>(FindObjectsInactive.Include).Length}");
        Debug.Log($"[CodexSceneValidator] MainCenters: {Object.FindObjectsByType<MainCenter>(FindObjectsInactive.Include).Length}");
        Debug.Log($"[CodexSceneValidator] TurretGuns: {Object.FindObjectsByType<TurretGun>(FindObjectsInactive.Include).Length}");
        Debug.Log($"[CodexSceneValidator] Shops: {Object.FindObjectsByType<ShopUI>(FindObjectsInactive.Include).Length}");

        if (issues.Count > 0)
        {
            foreach (string issue in issues)
                Debug.LogError($"[CodexSceneValidator] {issue}");

            throw new InvalidOperationException($"Scene validation failed. Issue count: {issues.Count}");
        }

        Debug.Log("[CodexSceneValidator] Scene validation passed.");
    }

    static void ValidateGameObjectTree(GameObject gameObject, List<string> issues, ref int gameObjectCount, ref int componentCount)
    {
        gameObjectCount++;

        Component[] components = gameObject.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            Component component = components[i];
            if (component == null)
            {
                issues.Add($"Missing script on GameObject: {GetPath(gameObject)}");
                continue;
            }

            componentCount++;
            ValidateMissingObjectReferences(component, issues);
        }

        foreach (Transform child in gameObject.transform)
            ValidateGameObjectTree(child.gameObject, issues, ref gameObjectCount, ref componentCount);
    }

    static void ValidateMissingObjectReferences(Component component, List<string> issues)
    {
        SerializedObject serializedObject = new SerializedObject(component);
        SerializedProperty property = serializedObject.GetIterator();

        while (property.NextVisible(true))
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
                continue;

#pragma warning disable CS0618
            bool hasMissingReference = property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0;
#pragma warning restore CS0618

            if (hasMissingReference)
                issues.Add($"Missing object reference: {GetPath(component.gameObject)} / {component.GetType().Name}.{property.propertyPath}");
        }
    }

    static void RepairMissingReferences(string scenePath)
    {
        Debug.Log($"[CodexSceneValidator] Repairing missing references in scene: {scenePath}");

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
            throw new InvalidOperationException($"Scene load failed: {scenePath}");

        int repairedCount = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
            RepairGameObjectTree(root, ref repairedCount);

        if (repairedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        Debug.Log($"[CodexSceneValidator] Repaired missing references: {repairedCount}");
    }

    static void RepairGameplayWiring(string scenePath)
    {
        Debug.Log($"[CodexSceneValidator] Repairing gameplay wiring in scene: {scenePath}");

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
            throw new InvalidOperationException($"Scene load failed: {scenePath}");

        bool changed = false;

        Player player = Object.FindAnyObjectByType<Player>(FindObjectsInactive.Include);
        if (player != null)
        {
            changed |= EnsureComponent<PlayerDataManager>(player.gameObject);
            changed |= EnsureComponent<PlayerInputHandler>(player.gameObject);
            changed |= EnsureComponent<PlayerCombatController>(player.gameObject);
            changed |= EnsureComponent<PlayerProgressionController>(player.gameObject);
            changed |= EnsureComponent<PlayerEquipmentController>(player.gameObject);
            changed |= EnsureComponent<PlayerInteractionController>(player.gameObject);
            changed |= EnsureComponent<PlayerShopController>(player.gameObject);
            changed |= EnsureComponent<PlayerHealthController>(player.gameObject);
        }

        PlayTimeUI playTimeUI = Object.FindAnyObjectByType<PlayTimeUI>(FindObjectsInactive.Include);
        if (playTimeUI != null)
        {
            TextMeshProUGUI timeText = FindTextByName("playTime Text");
            ShopUI shopUI = Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);

            SerializedObject serializedPlayTime = new SerializedObject(playTimeUI);
            changed |= SetObjectReference(serializedPlayTime, "timeUIText", timeText);
            changed |= SetObjectReference(serializedPlayTime, "shopUI", shopUI);
            serializedPlayTime.ApplyModifiedPropertiesWithoutUndo();
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        Debug.Log($"[CodexSceneValidator] Gameplay wiring repaired. changed={changed}");
    }

    static void RepairGameObjectTree(GameObject gameObject, ref int repairedCount)
    {
        foreach (Component component in gameObject.GetComponents<Component>())
        {
            if (component == null)
                continue;

            SerializedObject serializedObject = new SerializedObject(component);
            SerializedProperty property = serializedObject.GetIterator();
            bool changed = false;

            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference)
                    continue;

#pragma warning disable CS0618
                bool hasMissingReference = property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0;
#pragma warning restore CS0618

                if (!hasMissingReference)
                    continue;

                Debug.Log($"[CodexSceneValidator] Clearing missing reference: {GetPath(component.gameObject)} / {component.GetType().Name}.{property.propertyPath}");
                property.objectReferenceValue = null;
                repairedCount++;
                changed = true;
            }

            if (changed)
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        foreach (Transform child in gameObject.transform)
            RepairGameObjectTree(child.gameObject, ref repairedCount);
    }

    static bool EnsureComponent<T>(GameObject gameObject) where T : Component
    {
        if (gameObject.GetComponent<T>() != null)
            return false;

        gameObject.AddComponent<T>();
        Debug.Log($"[CodexSceneValidator] Added component {typeof(T).Name} to {GetPath(gameObject)}");
        return true;
    }

    static bool SetObjectReference(SerializedObject serializedObject, string propertyName, Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null || property.objectReferenceValue == value)
            return false;

        property.objectReferenceValue = value;
        Debug.Log($"[CodexSceneValidator] Set {serializedObject.targetObject.GetType().Name}.{propertyName} = {(value != null ? value.name : "null")}");
        return true;
    }

    static TextMeshProUGUI FindTextByName(string objectName)
    {
        TextMeshProUGUI[] texts = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        foreach (TextMeshProUGUI text in texts)
        {
            if (text != null && text.gameObject.name == objectName)
                return text;
        }

        return null;
    }

    static void ValidateSceneGameplayObjects(List<string> issues)
    {
        RequireExactlyOne<Player>(issues, "Player");
        RequireAtLeastOne<PlayerMovement>(issues, "PlayerMovement");
        RequireAtLeastOne<MonsterSpawner>(issues, "MonsterSpawner");
        RequireAtLeastOne<MainCenter>(issues, "MainCenter");
        RequireAtLeastOne<StatusUI>(issues, "StatusUI");
        RequireAtLeastOne<ShopUI>(issues, "ShopUI");
        RequireAtLeastOne<GameEndUI>(issues, "GameEndUI");
        RequireAtLeastOne<PlayTimeUI>(issues, "PlayTimeUI");

        Player player = Object.FindAnyObjectByType<Player>(FindObjectsInactive.Include);
        if (player != null)
        {
            if (player.GetComponent<PlayerDataManager>() == null)
                Debug.Log("[CodexSceneValidator] PlayerDataManager is not serialized on Player. Player.Awake will add it at runtime.");

            if (player.weapons == null || player.weapons.Length == 0)
                issues.Add("Player.weapons is empty.");

            if (player.hasWeapons == null || player.hasWeapons.Length == 0)
                issues.Add("Player.hasWeapons is empty.");
        }
    }

    static void RequireExactlyOne<T>(List<string> issues, string label) where T : Object
    {
        int count = Object.FindObjectsByType<T>(FindObjectsInactive.Include).Length;
        if (count != 1)
            issues.Add($"{label} count should be 1, actual: {count}");
    }

    static void RequireAtLeastOne<T>(List<string> issues, string label) where T : Object
    {
        int count = Object.FindObjectsByType<T>(FindObjectsInactive.Include).Length;
        if (count < 1)
            issues.Add($"{label} count should be at least 1, actual: {count}");
    }

    static string GetPath(GameObject gameObject)
    {
        string path = gameObject.name;
        Transform current = gameObject.transform.parent;

        while (current != null)
        {
            path = $"{current.name}/{path}";
            current = current.parent;
        }

        return path;
    }
}
