using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class PlayerVisualUpgradeSetup
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string SourceFolder = "Assets/Art/ImportedPlayer/DudeMonster";
    private const string AnimationFolder = "Assets/Animations/Player";
    private const string ControllerPath = AnimationFolder + "/Player.controller";
    private const string IdleTexturePath = SourceFolder + "/Dude_Monster_Idle_4.png";
    private const string WalkTexturePath = SourceFolder + "/Dude_Monster_Walk_6.png";
    private const string RunTexturePath = SourceFolder + "/Dude_Monster_Run_6.png";

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall += TrySetup;
    }

    private static void TrySetup()
    {
        if (!File.Exists(PlayerPrefabPath) || !File.Exists(IdleTexturePath) || !File.Exists(WalkTexturePath) || !File.Exists(RunTexturePath))
        {
            return;
        }

        EnsureFolder(AnimationFolder);
        ConfigureTexture(IdleTexturePath);
        ConfigureTexture(WalkTexturePath);
        ConfigureTexture(RunTexturePath);
        AssetDatabase.Refresh();

        Sprite[] idleSprites = LoadSprites(IdleTexturePath);
        Sprite[] walkSprites = LoadSprites(WalkTexturePath);
        Sprite[] runSprites = LoadSprites(RunTexturePath);
        if (idleSprites.Length == 0 || walkSprites.Length == 0 || runSprites.Length == 0)
        {
            return;
        }

        AnimationClip idleClip = CreateSpriteClip(AnimationFolder + "/Player_Idle.anim", idleSprites, 10f, true);
        AnimationClip walkClip = CreateSpriteClip(AnimationFolder + "/Player_Walk.anim", walkSprites, 12f, true);
        AnimationClip runClip = CreateSpriteClip(AnimationFolder + "/Player_Run.anim", runSprites, 14f, true);
        AnimatorController controller = CreateController(idleClip, walkClip, runClip);
        UpdatePlayerPrefab(controller, idleSprites[0]);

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

    private static void ConfigureTexture(string texturePath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        Match match = Regex.Match(Path.GetFileNameWithoutExtension(texturePath), @"_(\d+)$");
        if (!match.Success)
        {
            return;
        }

        int frameCount = int.Parse(match.Groups[1].Value);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null || frameCount <= 0)
        {
            return;
        }

        int frameWidth = texture.width / frameCount;
        int frameHeight = texture.height;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.spritePixelsPerUnit = 24f;
        importer.spritesheet = BuildSpriteMeta(texture.name, frameCount, frameWidth, frameHeight);
        importer.SaveAndReimport();
    }

    private static SpriteMetaData[] BuildSpriteMeta(string textureName, int frameCount, int frameWidth, int frameHeight)
    {
        var frames = new SpriteMetaData[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            frames[i] = new SpriteMetaData
            {
                alignment = (int)SpriteAlignment.Center,
                name = textureName + "_" + i,
                pivot = new Vector2(0.5f, 0.5f),
                rect = new Rect(i * frameWidth, 0, frameWidth, frameHeight)
            };
        }

        return frames;
    }

    private static Sprite[] LoadSprites(string texturePath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
        var sprites = new List<Sprite>();
        foreach (Object asset in assets)
        {
            if (asset is Sprite sprite)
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

    private static AnimatorController CreateController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip runClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        controller.parameters = new[]
        {
            new AnimatorControllerParameter
            {
                name = "Speed",
                type = AnimatorControllerParameterType.Float
            },
            new AnimatorControllerParameter
            {
                name = "LookAngle180",
                type = AnimatorControllerParameterType.Float
            }
        };

        AnimatorControllerLayer layer = controller.layers[0];
        AnimatorStateMachine stateMachine = layer.stateMachine;
        AnimatorState state = FindState(stateMachine, "Locomotion") ?? stateMachine.AddState("Locomotion");
        BlendTree aimBlendTree = FindBlendTree("Player Look 180");
        if (aimBlendTree == null)
        {
            aimBlendTree = new BlendTree
            {
                name = "Player Look 180"
            };
            AssetDatabase.AddObjectToAsset(aimBlendTree, controller);
        }

        BlendTree downTree = GetOrCreateSubBlendTree(controller, "Player Look Down");
        BlendTree forwardTree = GetOrCreateSubBlendTree(controller, "Player Look Forward");
        BlendTree upTree = GetOrCreateSubBlendTree(controller, "Player Look Up");

        ConfigureSpeedBlendTree(downTree, idleClip, walkClip, runClip);
        ConfigureSpeedBlendTree(forwardTree, idleClip, walkClip, runClip);
        ConfigureSpeedBlendTree(upTree, idleClip, walkClip, runClip);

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

    private static void ConfigureSpeedBlendTree(BlendTree blendTree, AnimationClip idleClip, AnimationClip walkClip, AnimationClip runClip)
    {
        blendTree.blendType = BlendTreeType.Simple1D;
        blendTree.blendParameter = "Speed";
        blendTree.useAutomaticThresholds = false;
        blendTree.children = new[]
        {
            new ChildMotion { motion = idleClip, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = walkClip, threshold = 0.45f, timeScale = 1f },
            new ChildMotion { motion = runClip, threshold = 1f, timeScale = 1f }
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

    private static BlendTree FindBlendTree(string blendTreeName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ControllerPath);
        foreach (Object asset in assets)
        {
            if (asset is BlendTree tree && tree.name == blendTreeName)
            {
                return tree;
            }
        }

        return null;
    }

    private static BlendTree GetOrCreateSubBlendTree(AnimatorController controller, string blendTreeName)
    {
        BlendTree blendTree = FindBlendTree(blendTreeName);
        if (blendTree != null)
        {
            return blendTree;
        }

        blendTree = new BlendTree
        {
            name = blendTreeName
        };
        AssetDatabase.AddObjectToAsset(blendTree, controller);
        return blendTree;
    }

    private static void UpdatePlayerPrefab(RuntimeAnimatorController controller, Sprite defaultSprite)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

        Animator animator = prefabRoot.GetComponent<Animator>();
        if (animator == null)
        {
            animator = prefabRoot.AddComponent<Animator>();
        }

        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
        if (renderer != null)
        {
            renderer.sprite = defaultSprite;
        }

        Transform visionPivot = prefabRoot.transform.Find("Point Light 2D (1)");

        prefabRoot.transform.localScale = new Vector3(1.1f, 1.1f, 1f);

        CircleCollider2D collider = prefabRoot.GetComponent<CircleCollider2D>();
        if (collider != null)
        {
            collider.offset = new Vector2(0f, -0.05f);
            collider.radius = 0.5f;
        }

        PlayerMovement movement = prefabRoot.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            SerializedObject serializedMovement = new SerializedObject(movement);
            SerializedProperty animatorProperty = serializedMovement.FindProperty("animator");
            SerializedProperty spriteRendererProperty = serializedMovement.FindProperty("spriteRenderer");
            SerializedProperty visionPivotProperty = serializedMovement.FindProperty("visionPivot");
            if (animatorProperty != null)
            {
                animatorProperty.objectReferenceValue = animator;
            }
            if (spriteRendererProperty != null)
            {
                spriteRendererProperty.objectReferenceValue = renderer;
            }
            if (visionPivotProperty != null)
            {
                visionPivotProperty.objectReferenceValue = visionPivot;
            }
            serializedMovement.ApplyModifiedPropertiesWithoutUndo();
        }

        PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
        PrefabUtility.UnloadPrefabContents(prefabRoot);
    }
}
