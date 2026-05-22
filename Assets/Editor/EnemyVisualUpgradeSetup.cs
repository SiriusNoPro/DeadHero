using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class EnemyVisualUpgradeSetup
{
    private static readonly EnemyImportDefinition[] Definitions =
    {
        new EnemyImportDefinition("Wraith_01", new Vector3(1.35f, 1.35f, 1f), new Vector2(0f, -0.08f), 0.52f),
        new EnemyImportDefinition("Wraith_02", new Vector3(1.35f, 1.35f, 1f), new Vector2(0f, -0.08f), 0.52f),
        new EnemyImportDefinition("Wraith_03", new Vector3(1.35f, 1.35f, 1f), new Vector2(0f, -0.08f), 0.52f)
    };

    private const string SourceFolder = "Assets/Art/ImportedEnemy";
    private const string AnimationRoot = "Assets/Animations/Enemy";
    private const string ProfileRoot = "Assets/Resources/EnemyProfiles";

    private readonly struct EnemyImportDefinition
    {
        public EnemyImportDefinition(string id, Vector3 scale, Vector2 colliderOffset, float colliderRadius)
        {
            Id = id;
            Scale = scale;
            ColliderOffset = colliderOffset;
            ColliderRadius = colliderRadius;
        }

        public string Id { get; }
        public Vector3 Scale { get; }
        public Vector2 ColliderOffset { get; }
        public float ColliderRadius { get; }
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall += TrySetup;
    }

    private static void TrySetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            return;
        }

        EnsureFolder(AnimationRoot);
        EnsureFolder(ProfileRoot);

        foreach (EnemyImportDefinition definition in Definitions)
        {
            string idleFolder = SourceFolder + "/" + definition.Id + "/Idle";
            string walkFolder = SourceFolder + "/" + definition.Id + "/Walking";
            if (!Directory.Exists(idleFolder) || !Directory.Exists(walkFolder))
            {
                continue;
            }

            ConfigureFolder(idleFolder);
            ConfigureFolder(walkFolder);
            AssetDatabase.Refresh();

            Sprite[] idleSprites = LoadSprites(idleFolder);
            Sprite[] walkSprites = LoadSprites(walkFolder);
            if (idleSprites.Length == 0 || walkSprites.Length == 0)
            {
                continue;
            }

            string animationFolder = AnimationRoot + "/" + definition.Id;
            EnsureFolder(animationFolder);

            AnimationClip idleClip = CreateSpriteClip(animationFolder + "/" + definition.Id + "_Idle.anim", idleSprites, 10f, true);
            AnimationClip walkClip = CreateSpriteClip(animationFolder + "/" + definition.Id + "_Walk.anim", walkSprites, 12f, true);
            AnimatorController controller = CreateController(animationFolder + "/" + definition.Id + ".controller", idleClip, walkClip, definition.Id);
            CreateOrUpdateProfile(definition, controller, idleSprites[0]);
        }

        AssetDatabase.SaveAssets();
    }

    private static void EnsureFolder(string assetPath)
    {
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }

    private static void ConfigureFolder(string folderPath)
    {
        foreach (string filePath in Directory.GetFiles(folderPath, "*.png"))
        {
            string assetPath = filePath.Replace('\\', '/');
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = 320f;
            importer.SaveAndReimport();
        }
    }

    private static Sprite[] LoadSprites(string folderPath)
    {
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath });
        var sprites = new List<Sprite>();
        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite != null)
            {
                sprites.Add(sprite);
            }
        }

        sprites.Sort((a, b) => EditorUtility.NaturalCompare(a.name, b.name));
        return sprites.ToArray();
    }

    private static AnimationClip CreateSpriteClip(string clipPath, Sprite[] sprites, float sampleRate, bool loop)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, clipPath);
        }

        clip.frameRate = sampleRate;
        EditorCurveBinding spriteBinding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite"
        };

        var keyframes = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            keyframes[i] = new ObjectReferenceKeyframe
            {
                time = i / sampleRate,
                value = sprites[i]
            };
        }

        AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keyframes);

        SerializedObject serializedClip = new SerializedObject(clip);
        SerializedProperty settings = serializedClip.FindProperty("m_AnimationClipSettings");
        if (settings != null)
        {
            settings.FindPropertyRelative("m_LoopTime").boolValue = loop;
            settings.FindPropertyRelative("m_StopTime").floatValue = sprites.Length / sampleRate;
        }

        serializedClip.ApplyModifiedProperties();
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimatorController CreateController(string controllerPath, AnimationClip idleClip, AnimationClip walkClip, string id)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        }

        controller.parameters = new[]
        {
            new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float },
            new AnimatorControllerParameter { name = "LookAngle180", type = AnimatorControllerParameterType.Float }
        };

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState state = FindState(stateMachine, "Locomotion") ?? stateMachine.AddState("Locomotion");

        BlendTree aimBlendTree = GetOrCreateBlendTree(controller, controllerPath, id + " Look 180");
        BlendTree downTree = GetOrCreateBlendTree(controller, controllerPath, id + " Look Down");
        BlendTree forwardTree = GetOrCreateBlendTree(controller, controllerPath, id + " Look Forward");
        BlendTree upTree = GetOrCreateBlendTree(controller, controllerPath, id + " Look Up");

        ConfigureSpeedBlendTree(downTree, idleClip, walkClip);
        ConfigureSpeedBlendTree(forwardTree, idleClip, walkClip);
        ConfigureSpeedBlendTree(upTree, idleClip, walkClip);

        state.name = "Locomotion";
        state.writeDefaultValues = true;
        state.motion = aimBlendTree;

        aimBlendTree.blendType = BlendTreeType.Simple1D;
        aimBlendTree.blendParameter = "LookAngle180";
        aimBlendTree.useAutomaticThresholds = false;
        aimBlendTree.children = new[]
        {
            new ChildMotion { motion = downTree, threshold = -1f, timeScale = 1f },
            new ChildMotion { motion = forwardTree, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = upTree, threshold = 1f, timeScale = 1f }
        };

        stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void ConfigureSpeedBlendTree(BlendTree blendTree, AnimationClip idleClip, AnimationClip walkClip)
    {
        blendTree.blendType = BlendTreeType.Simple1D;
        blendTree.blendParameter = "Speed";
        blendTree.useAutomaticThresholds = false;
        blendTree.children = new[]
        {
            new ChildMotion { motion = idleClip, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = walkClip, threshold = 1f, timeScale = 1f }
        };
        EditorUtility.SetDirty(blendTree);
    }

    private static AnimatorState FindState(AnimatorStateMachine stateMachine, string stateName)
    {
        foreach (ChildAnimatorState childState in stateMachine.states)
        {
            if (childState.state != null && childState.state.name == stateName)
            {
                return childState.state;
            }
        }

        return null;
    }

    private static BlendTree GetOrCreateBlendTree(AnimatorController controller, string controllerPath, string blendTreeName)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(controllerPath))
        {
            if (asset is BlendTree tree && tree.name == blendTreeName)
            {
                return tree;
            }
        }

        BlendTree blendTree = new BlendTree { name = blendTreeName };
        AssetDatabase.AddObjectToAsset(blendTree, controller);
        return blendTree;
    }

    private static void CreateOrUpdateProfile(EnemyImportDefinition definition, RuntimeAnimatorController controller, Sprite defaultSprite)
    {
        string profilePath = ProfileRoot + "/" + definition.Id + ".asset";
        EnemyVisualProfile profile = AssetDatabase.LoadAssetAtPath<EnemyVisualProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<EnemyVisualProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        profile.controller = controller;
        profile.defaultSprite = defaultSprite;
        profile.scale = definition.Scale;
        profile.colliderOffset = definition.ColliderOffset;
        profile.colliderRadius = definition.ColliderRadius;
        EditorUtility.SetDirty(profile);
    }
}
