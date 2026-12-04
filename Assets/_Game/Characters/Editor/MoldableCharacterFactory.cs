#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Genera los 4 nuevos arquetipos de personajes moldeables (Estilizado, Coloso, Bot, Criatura),
/// sus mallas esqueléticas con BlendShapes, animaciones y prefabs listos para ProbadorDeAssets.
/// </summary>
public static class MoldableCharacterFactory
{
    public const string OutDir = "Assets/_Game/Characters/Generated/";
    public static readonly string[] Archetypes = { "Estilizado", "Coloso", "Bot", "Criatura" };

    public sealed class RigSpec
    {
        public string Name;
        public bool IsRobot, IsCreature;
        public float HipY, ChestY, NeckY, HeadCenterY;
        public Vector3 HeadSize;
        public float ChestW, ChestD, WaistW, WaistD, TorsoH;
        public float ShoulderX, ShoulderY, ElbowY, WristY, ArmR, HandR;
        public float LegX, HipJointY, KneeY, AnkleY, LegR, FootLen, FootW, FootH;
        public int DefaultPreset;
    }

    static readonly RigSpec[] Specs =
    {
        new RigSpec
        {
            Name = "Estilizado",
            HipY = 0.88f, ChestY = 1.12f, NeckY = 1.38f, HeadCenterY = 1.60f,
            HeadSize = new Vector3(0.36f, 0.38f, 0.35f),
            ChestW = 0.44f, ChestD = 0.28f, WaistW = 0.34f, WaistD = 0.24f, TorsoH = 0.50f,
            ShoulderX = 0.28f, ShoulderY = 1.31f, ElbowY = 1.04f, WristY = 0.80f, ArmR = 0.068f, HandR = 0.078f,
            LegX = 0.115f, HipJointY = 0.84f, KneeY = 0.48f, AnkleY = 0.11f, LegR = 0.085f,
            FootLen = 0.25f, FootW = 0.14f, FootH = 0.10f,
            DefaultPreset = 0
        },
        new RigSpec
        {
            Name = "Coloso",
            HipY = 0.94f, ChestY = 1.28f, NeckY = 1.66f, HeadCenterY = 1.88f,
            HeadSize = new Vector3(0.42f, 0.40f, 0.40f),
            ChestW = 0.74f, ChestD = 0.46f, WaistW = 0.52f, WaistD = 0.38f, TorsoH = 0.72f,
            ShoulderX = 0.46f, ShoulderY = 1.56f, ElbowY = 1.20f, WristY = 0.86f, ArmR = 0.115f, HandR = 0.135f,
            LegX = 0.185f, HipJointY = 0.88f, KneeY = 0.49f, AnkleY = 0.13f, LegR = 0.135f,
            FootLen = 0.33f, FootW = 0.20f, FootH = 0.13f,
            DefaultPreset = 1
        },
        new RigSpec
        {
            Name = "Bot", IsRobot = true,
            HipY = 0.82f, ChestY = 1.08f, NeckY = 1.34f, HeadCenterY = 1.56f,
            HeadSize = new Vector3(0.42f, 0.34f, 0.36f),
            ChestW = 0.48f, ChestD = 0.34f, WaistW = 0.32f, WaistD = 0.26f, TorsoH = 0.50f,
            ShoulderX = 0.32f, ShoulderY = 1.26f, ElbowY = 1.00f, WristY = 0.76f, ArmR = 0.072f, HandR = 0.088f,
            LegX = 0.13f, HipJointY = 0.78f, KneeY = 0.44f, AnkleY = 0.11f, LegR = 0.088f,
            FootLen = 0.28f, FootW = 0.16f, FootH = 0.11f,
            DefaultPreset = 4
        },
        new RigSpec
        {
            Name = "Criatura", IsCreature = true,
            HipY = 0.66f, ChestY = 0.92f, NeckY = 1.16f, HeadCenterY = 1.36f,
            HeadSize = new Vector3(0.44f, 0.36f, 0.46f),
            ChestW = 0.46f, ChestD = 0.38f, WaistW = 0.54f, WaistD = 0.46f, TorsoH = 0.52f,
            ShoulderX = 0.30f, ShoulderY = 1.08f, ElbowY = 0.86f, WristY = 0.66f, ArmR = 0.072f, HandR = 0.085f,
            LegX = 0.16f, HipJointY = 0.62f, KneeY = 0.36f, AnkleY = 0.11f, LegR = 0.105f,
            FootLen = 0.28f, FootW = 0.17f, FootH = 0.10f,
            DefaultPreset = 2
        }
    };

    [MenuItem("Multiverse/Probador de assets/Regenerar personajes moldeables")]
    public static void BuildAllMenu() => Debug.Log(BuildAll());

    public static string BuildAll()
    {
        Directory.CreateDirectory(OutDir);
        var log = new List<string>();
        foreach (var spec in Specs)
        {
            BuildCharacter(spec);
            log.Add(spec.Name);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "OK generados: " + string.Join(", ", log);
    }

    static void BuildCharacter(RigSpec s)
    {
        string meshAssetPath = OutDir + s.Name + "_Meshes.asset";
        string ctrlPath = OutDir + s.Name + "_Probador.controller";
        string prefabPath = OutDir + s.Name + ".prefab";

        AssetDatabase.DeleteAsset(meshAssetPath);
        AssetDatabase.DeleteAsset(ctrlPath);

        var root = new GameObject(s.Name);
        var armGo = new GameObject("Armature");
        armGo.transform.SetParent(root.transform, false);

        // Construir jerarquía de huesos en pose neutra (identidad)
        var bonesList = new List<Transform>();
        var boneMap = new Dictionary<string, int>();
        Transform AddBone(string name, Vector3 worldPos, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            boneMap[name] = bonesList.Count;
            bonesList.Add(go.transform);
            return go.transform;
        }

        var bRoot = AddBone("Root", Vector3.zero, armGo.transform);
        var bHips = AddBone("Hips", new Vector3(0, s.HipY, 0), bRoot);
        var bChest = AddBone("Chest", new Vector3(0, s.ChestY, 0), bHips);
        var bHead = AddBone("Head", new Vector3(0, s.NeckY, 0), bChest);

        var bUAL = AddBone("UpperArm.L", new Vector3(-s.ShoulderX, s.ShoulderY, 0), bChest);
        var bLAL = AddBone("LowerArm.L", new Vector3(-s.ShoulderX, s.ElbowY, 0), bUAL);
        var bHandL = AddBone("Hand.L", new Vector3(-s.ShoulderX, s.WristY, 0), bLAL);

        var bUAR = AddBone("UpperArm.R", new Vector3(s.ShoulderX, s.ShoulderY, 0), bChest);
        var bLAR = AddBone("LowerArm.R", new Vector3(s.ShoulderX, s.ElbowY, 0), bUAR);
        var bHandR = AddBone("Hand.R", new Vector3(s.ShoulderX, s.WristY, 0), bLAR);

        var bULL = AddBone("UpperLeg.L", new Vector3(-s.LegX, s.HipJointY, 0), bHips);
        var bLLL = AddBone("LowerLeg.L", new Vector3(-s.LegX, s.KneeY, 0), bULL);
        var bFootL = AddBone("Foot.L", new Vector3(-s.LegX, s.AnkleY, 0), bLLL);

        var bULR = AddBone("UpperLeg.R", new Vector3(s.LegX, s.HipJointY, 0), bHips);
        var bLLR = AddBone("LowerLeg.R", new Vector3(s.LegX, s.KneeY, 0), bULR);
        var bFootR = AddBone("Foot.R", new Vector3(s.LegX, s.AnkleY, 0), bLLR);

        Transform bTail1 = null, bTail2 = null;
        if (s.IsCreature)
        {
            bTail1 = AddBone("Tail1", new Vector3(0, s.HipY - 0.04f, -s.WaistD * 0.45f), bHips);
            bTail2 = AddBone("Tail2", new Vector3(0, s.HipY - 0.02f, -s.WaistD * 0.45f - 0.22f), bTail1);
        }

        var bones = bonesList.ToArray();
        var bindposes = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            bindposes[i] = bones[i].worldToLocalMatrix * root.transform.localToWorldMatrix;

        Func<Vector3, BoneWeight> autoWeight = wp => AutoWeight(wp, s, boneMap);
        Func<Vector3, BoneWeight> torsoWeight = wp =>
        {
            int hips = boneMap["Hips"], chest = boneMap["Chest"];
            float t = Mathf.Clamp01((wp.y - s.HipY) / Mathf.Max(0.1f, s.ChestY - s.HipY));
            return CharacterMeshBuilder.Blend2(chest, t, hips, 1f - t);
        };

        var meshes = new List<Mesh>();
        void AddPiece(string pieceName, Action<CharacterMeshBuilder> build)
        {
            var b = new CharacterMeshBuilder(boneMap, autoWeight, torsoWeight);
            build(b);
            var mesh = b.BuildMesh(pieceName, bindposes, s.HipY, s.ChestY, s.NeckY);
            meshes.Add(mesh);

            var go = new GameObject(pieceName);
            go.transform.SetParent(root.transform, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bHips;
            smr.updateWhenOffscreen = true;
        }

        // Construir cuerpo + todas las piezas de ropa y disfraces
        BuildBody(s, AddPiece);
        BuildHeadgear(s, AddPiece);
        BuildFaceAccessories(s, AddPiece);
        BuildTorsoGarments(s, AddPiece);
        BuildShoulders(s, AddPiece);
        BuildWaistGarments(s, AddPiece);
        BuildPants(s, AddPiece);
        BuildFootwear(s, AddPiece);
        BuildBackpieces(s, AddPiece);
        BuildHandProps(s, AddPiece);

        // Guardar todas las mallas en un solo .asset limpio
        var holder = ScriptableObject.CreateInstance<GeneratedMeshPack>();
        holder.meshes = meshes.ToArray();
        AssetDatabase.CreateAsset(holder, meshAssetPath);
        foreach (var m in meshes) AssetDatabase.AddObjectToAsset(m, meshAssetPath);

        // Animaciones y AnimatorController
        var ctrl = BuildAnimatorController(s, ctrlPath, armGo.transform, bTail1 != null);
        var anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var look = root.AddComponent<MoldableCharacterLook>();
        look.archetype = s.Name;
        var p = MoldableCharacterLook.Presets[s.DefaultPreset];
        look.presetIndex = s.DefaultPreset;
        look.mold = p.Mold;
        look.pattern = p.Pattern;
        look.smoothness = p.Smoothness;
        look.metallic = p.Metallic;
        look.colorSel = (int[])p.Colors.Clone();

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    static BoneWeight AutoWeight(Vector3 wp, RigSpec s, Dictionary<string, int> bm)
    {
        int hips = bm["Hips"], chest = bm["Chest"], head = bm["Head"];
        if (wp.y >= s.NeckY + 0.04f) return new BoneWeight { boneIndex0 = head, weight0 = 1f };

        // Brazos si está claramente fuera del torso
        float torsoHalfW = Mathf.Lerp(s.WaistW, s.ChestW, Mathf.Clamp01((wp.y - s.HipY) / s.TorsoH)) * 0.5f;
        if (Mathf.Abs(wp.x) > torsoHalfW + 0.045f && wp.y > s.WristY - 0.12f && wp.y < s.NeckY + 0.06f)
        {
            bool left = wp.x < 0f;
            int ua = bm[left ? "UpperArm.L" : "UpperArm.R"];
            int la = bm[left ? "LowerArm.L" : "LowerArm.R"];
            int ha = bm[left ? "Hand.L" : "Hand.R"];
            if (wp.y <= s.WristY + 0.04f) return new BoneWeight { boneIndex0 = ha, weight0 = 1f };
            if (wp.y < s.ElbowY)
            {
                float t = Mathf.Clamp01((wp.y - s.WristY) / Mathf.Max(0.05f, s.ElbowY - s.WristY));
                return CharacterMeshBuilder.Blend2(la, 0.7f + 0.3f * t, ha, 0.3f * (1f - t));
            }
            float tu = Mathf.Clamp01((wp.y - s.ElbowY) / Mathf.Max(0.05f, s.ShoulderY - s.ElbowY));
            return CharacterMeshBuilder.Blend2(ua, tu, la, 1f - tu);
        }

        // Piernas por debajo de la cadera
        if (wp.y < s.HipJointY - 0.03f && wp.z > -s.WaistD * 0.65f)
        {
            bool left = wp.x < 0f;
            int ul = bm[left ? "UpperLeg.L" : "UpperLeg.R"];
            int ll = bm[left ? "LowerLeg.L" : "LowerLeg.R"];
            int ft = bm[left ? "Foot.L" : "Foot.R"];
            if (wp.y <= s.AnkleY + 0.03f) return new BoneWeight { boneIndex0 = ft, weight0 = 1f };
            if (wp.y < s.KneeY)
            {
                float t = Mathf.Clamp01((wp.y - s.AnkleY) / Mathf.Max(0.05f, s.KneeY - s.AnkleY));
                return CharacterMeshBuilder.Blend2(ll, 0.6f + 0.4f * t, ft, 0.4f * (1f - t));
            }
            float tk = Mathf.Clamp01((wp.y - s.KneeY) / Mathf.Max(0.05f, s.HipJointY - s.KneeY));
            return CharacterMeshBuilder.Blend2(ul, tk, ll, 1f - tk);
        }

        // Torso suave entre Hips y Chest
        float torsoT = Mathf.Clamp01((wp.y - s.HipY) / Mathf.Max(0.1f, s.ChestY - s.HipY));
        return CharacterMeshBuilder.Blend2(chest, torsoT, hips, 1f - torsoT);
    }

    // ---------------------------------------------------------------- Cuerpo Base
    static void BuildBody(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float hw = s.HeadSize.x, hh = s.HeadSize.y, hd = s.HeadSize.z;
        float hy = s.HeadCenterY, frontZ = hd * 0.5f;

        add("Cuerpo_Cabeza", b =>
        {
            string headCell = s.IsRobot ? "metal" : "skin";
            b.SuperBox(headCell, new Vector3(0, hy, 0), s.HeadSize, s.IsRobot ? 0.45f : 0.78f,
                taperBottom: s.IsRobot ? (Vector2?)null : new Vector2(s.Name == "Coloso" ? 1.05f : 0.88f, 0.92f),
                bone: "Head");

            // Cuello
            b.Cylinder(s.IsRobot ? "metal_dark" : "skin_shade",
                new Vector3(0, s.NeckY - 0.04f, 0), new Vector3(0, hy - hh * 0.42f, 0),
                hw * 0.26f, hw * 0.24f, bone: "Head", uSeg: 12);

            if (s.IsRobot)
            {
                // Visor brillante + ojos LED + antenas
                b.SuperBox("dark", new Vector3(0, hy + 0.01f, frontZ * 0.72f), new Vector3(hw * 0.78f, hh * 0.44f, hd * 0.42f), 0.4f, bone: "Head");
                b.SuperBox("magic", new Vector3(-hw * 0.16f, hy + 0.02f, frontZ + 0.01f), new Vector3(0.065f, 0.08f, 0.03f), 0.7f, bone: "Head");
                b.SuperBox("magic", new Vector3(hw * 0.16f, hy + 0.02f, frontZ + 0.01f), new Vector3(0.065f, 0.08f, 0.03f), 0.7f, bone: "Head");
                foreach (int side in new[] { -1, 1 })
                {
                    b.Cylinder("metal_dark", new Vector3(side * hw * 0.5f, hy, 0), new Vector3(side * (hw * 0.5f + 0.05f), hy, 0), 0.06f, 0.05f, bone: "Head");
                    b.SuperBox("accent", new Vector3(side * (hw * 0.5f + 0.06f), hy + 0.07f, 0), new Vector3(0.03f, 0.12f, 0.03f), 0.5f, bone: "Head");
                }
                b.Cylinder("metal_dark", new Vector3(0, hy + hh * 0.5f, 0), new Vector3(0, hy + hh * 0.5f + 0.11f, 0), 0.02f, 0.012f, bone: "Head");
                b.SuperBox("magic", new Vector3(0, hy + hh * 0.5f + 0.13f, 0), Vector3.one * 0.055f, 0.95f, bone: "Head");
            }
            else if (s.IsCreature)
            {
                // Hocico simpático + ojotes + orejas/cuernitos + colmillos
                b.SuperBox("skin", new Vector3(0, hy - 0.04f, frontZ * 0.75f), new Vector3(hw * 0.58f, hh * 0.42f, hd * 0.48f), 0.82f, bone: "Head");
                b.SuperBox("dark", new Vector3(-0.05f, hy + 0.01f, frontZ + 0.05f), new Vector3(0.026f, 0.022f, 0.02f), 0.9f, bone: "Head");
                b.SuperBox("dark", new Vector3(0.05f, hy + 0.01f, frontZ + 0.05f), new Vector3(0.026f, 0.022f, 0.02f), 0.9f, bone: "Head");
                b.SuperBox("white", new Vector3(-0.07f, hy - 0.09f, frontZ + 0.03f), new Vector3(0.03f, 0.045f, 0.02f), 0.6f, bone: "Head");
                b.SuperBox("white", new Vector3(0.07f, hy - 0.09f, frontZ + 0.03f), new Vector3(0.03f, 0.045f, 0.02f), 0.6f, bone: "Head");
                foreach (int side in new[] { -1, 1 })
                {
                    b.SuperBox("dark", new Vector3(side * hw * 0.25f, hy + 0.06f, frontZ * 0.74f), new Vector3(0.07f, 0.09f, 0.05f), 0.9f, bone: "Head");
                    b.SuperBox("white", new Vector3(side * hw * 0.24f, hy + 0.08f, frontZ * 0.78f + 0.01f), new Vector3(0.028f, 0.032f, 0.02f), 0.9f, bone: "Head");
                    b.SuperBox("cheek", new Vector3(side * hw * 0.36f, hy - 0.03f, frontZ * 0.65f), new Vector3(0.06f, 0.035f, 0.03f), 0.9f, bone: "Head");
                    b.Cylinder("hair", new Vector3(side * hw * 0.30f, hy + hh * 0.42f, -0.02f), new Vector3(side * hw * 0.40f, hy + hh * 0.66f, -0.04f), 0.055f, 0.015f, bone: "Head");
                }
            }
            else
            {
                // Estilizado y Coloso: cara expresiva cartoon
                float eyeX = hw * 0.21f, eyeY = hy + 0.015f, eyeZ = frontZ * 0.88f;
                foreach (int side in new[] { -1, 1 })
                {
                    b.SuperBox("white", new Vector3(side * eyeX, eyeY, eyeZ), new Vector3(0.072f, 0.082f, 0.035f), 0.9f, bone: "Head");
                    b.SuperBox("dark", new Vector3(side * eyeX, eyeY - 0.004f, eyeZ + 0.012f), new Vector3(0.044f, 0.054f, 0.025f), 0.9f, bone: "Head");
                    b.SuperBox("white", new Vector3(side * eyeX + 0.01f, eyeY + 0.012f, eyeZ + 0.022f), new Vector3(0.018f, 0.02f, 0.012f), 0.9f, bone: "Head");
                    b.SuperBox("hair", new Vector3(side * eyeX, eyeY + 0.068f, eyeZ), new Vector3(0.085f, s.Name == "Coloso" ? 0.036f : 0.024f, 0.03f), 0.6f,
                        euler: new Vector3(0, 0, side * (s.Name == "Coloso" ? -10f : 6f)), bone: "Head");
                    b.SuperBox("cheek", new Vector3(side * hw * 0.32f, hy - 0.055f, eyeZ - 0.015f), new Vector3(0.055f, 0.028f, 0.022f), 0.9f, bone: "Head");
                    b.SuperBox("skin", new Vector3(side * (hw * 0.51f), hy - 0.01f, -0.01f), new Vector3(0.05f, 0.09f, 0.05f), 0.85f, bone: "Head");
                }
                // Nariz y sonrisa
                b.SuperBox("skin_shade", new Vector3(0, hy - 0.03f, frontZ + 0.018f), new Vector3(0.055f, 0.048f, 0.055f), 0.85f, bone: "Head");
                b.SuperBox("dark", new Vector3(0, hy - 0.10f, frontZ * 0.87f), new Vector3(0.09f, 0.022f, 0.025f), 0.7f, bone: "Head");
                // Peinado base integrado para que sin gorro se vea completo
                b.SuperBox("hair", new Vector3(0, hy + hh * 0.30f, -0.02f), new Vector3(hw + 0.04f, hh * 0.45f, hd + 0.04f), 0.78f, bone: "Head");
                b.SuperBox("hair", new Vector3(0, hy + hh * 0.12f, -hd * 0.34f), new Vector3(hw + 0.03f, hh * 0.52f, hd * 0.38f), 0.75f, bone: "Head");
                b.SuperBox("hair", new Vector3(-hw * 0.18f, hy + hh * 0.44f, frontZ * 0.45f), new Vector3(hw * 0.48f, 0.11f, 0.16f), 0.85f, euler: new Vector3(12, 0, 14), bone: "Head");
                b.SuperBox("hair", new Vector3(hw * 0.18f, hy + hh * 0.42f, frontZ * 0.42f), new Vector3(hw * 0.42f, 0.10f, 0.15f), 0.85f, euler: new Vector3(10, 0, -16), bone: "Head");
            }
        });

        add("Cuerpo_TorsoYExtremidades", b =>
        {
            string bodyCell = s.IsRobot ? "metal_dark" : "skin";
            string trimCell = s.IsRobot ? "metal" : "skin_shade";

            // Torso base
            b.Loft(bodyCell, new[]
            {
                (s.HipY - 0.07f, s.WaistW * 0.46f, s.WaistD * 0.46f, Vector3.zero),
                (s.HipY + 0.04f, s.WaistW * 0.48f, s.WaistD * 0.48f, Vector3.zero),
                (s.ChestY,        s.ChestW * 0.48f, s.ChestD * 0.48f, Vector3.zero),
                (s.NeckY - 0.04f, s.ChestW * 0.34f, s.ChestD * 0.34f, Vector3.zero),
            }, uSeg: 18, role: CharacterMeshBuilder.MoldRole.Body);

            if (s.IsCreature)
            {
                // Barriguita clara y cola articulada
                b.SuperBox("secondary", new Vector3(0, s.HipY + 0.09f, s.WaistD * 0.24f), new Vector3(s.WaistW * 0.56f, s.TorsoH * 0.60f, s.WaistD * 0.36f), 0.9f, role: CharacterMeshBuilder.MoldRole.Body);
                b.Cylinder("skin", new Vector3(0, s.HipY - 0.02f, -s.WaistD * 0.38f), new Vector3(0, s.HipY, -s.WaistD * 0.45f - 0.22f), 0.11f, 0.07f, bone: "Tail1", role: CharacterMeshBuilder.MoldRole.Body);
                b.Cylinder("skin", new Vector3(0, s.HipY, -s.WaistD * 0.45f - 0.21f), new Vector3(0, s.HipY + 0.08f, -s.WaistD * 0.45f - 0.46f), 0.07f, 0.025f, bone: "Tail2", role: CharacterMeshBuilder.MoldRole.Body);
            }

            // Brazos y manos (desnudos / chasis base)
            foreach (int side in new[] { -1, 1 })
            {
                string sideS = side < 0 ? "L" : "R";
                float x = side * s.ShoulderX;
                b.SuperBox(trimCell, new Vector3(x, s.ShoulderY, 0), Vector3.one * (s.ArmR * 2.15f), 0.92f, bone: "UpperArm." + sideS);
                b.Cylinder(bodyCell, new Vector3(x, s.ShoulderY, 0), new Vector3(x, s.ElbowY, 0), s.ArmR, s.ArmR * 0.92f, bone: "UpperArm." + sideS);
                b.Cylinder(bodyCell, new Vector3(x, s.ElbowY, 0), new Vector3(x, s.WristY, 0), s.ArmR * 0.92f, s.ArmR * 0.82f, bone: "LowerArm." + sideS);
                b.SuperBox(s.IsRobot ? "metal" : "skin", new Vector3(x, s.WristY - s.HandR * 0.65f, 0.01f),
                    new Vector3(s.HandR * 1.7f, s.HandR * 1.9f, s.HandR * 1.8f), s.IsRobot ? 0.45f : 0.92f, bone: "Hand." + sideS);

                // Piernas base (muslo/pantorrilla)
                float lx = side * s.LegX;
                b.Cylinder(bodyCell, new Vector3(lx, s.HipJointY, 0), new Vector3(lx, s.KneeY, 0), s.LegR, s.LegR * 0.88f, bone: "UpperLeg." + sideS);
                b.Cylinder(bodyCell, new Vector3(lx, s.KneeY, 0), new Vector3(lx, s.AnkleY, 0), s.LegR * 0.86f, s.LegR * 0.76f, bone: "LowerLeg." + sideS);
            }
        });
    }

    // ---------------------------------------------------------------- Cabeza (Gorros y Cascos)
    static void BuildHeadgear(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float hw = s.HeadSize.x, hh = s.HeadSize.y, hd = s.HeadSize.z;
        float top = s.HeadCenterY + hh * 0.46f;
        float hy = s.HeadCenterY;

        add("Cabeza_Gorra", b =>
        {
            b.SuperBox("primary", new Vector3(0, top - 0.02f, -0.01f), new Vector3(hw + 0.09f, hh * 0.48f, hd + 0.09f), 0.92f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("primary", new Vector3(0, top - 0.11f, hd * 0.48f), new Vector3(hw * 0.90f, 0.036f, hd * 0.58f), 0.85f, euler: new Vector3(8, 0, 0), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("accent", new Vector3(0, top + hh * 0.23f, -0.01f), Vector3.one * 0.055f, 0.95f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_GorroLana", b =>
        {
            b.SuperBox("primary", new Vector3(0, top - 0.01f, -0.02f), new Vector3(hw + 0.11f, hh * 0.62f, hd + 0.11f), 0.88f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Torus("secondary", new Vector3(0, top - 0.11f, -0.01f), hw * 0.56f, 0.055f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("white", new Vector3(0, top + hh * 0.32f, -0.02f), Vector3.one * 0.12f, 0.95f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Yelmo", b =>
        {
            b.SuperBox("metal", new Vector3(0, hy + 0.04f, -0.01f), new Vector3(hw + 0.13f, hh + 0.14f, hd + 0.13f), 0.72f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("dark", new Vector3(0, hy + 0.02f, hd * 0.5f + 0.05f), new Vector3(hw * 0.74f, 0.085f, 0.05f), 0.4f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("gold", new Vector3(0, top + 0.08f, -0.01f), new Vector3(0.06f, 0.12f, hd + 0.10f), 0.5f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("accent", new Vector3(0, top + 0.16f, -0.07f), new Vector3(0.07f, 0.16f, hd * 0.9f), 0.85f, euler: new Vector3(-16, 0, 0), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Mago", b =>
        {
            b.Cylinder("primary", new Vector3(0, top - 0.06f, 0), new Vector3(0, top - 0.02f, 0), hw * 0.92f, hw * 0.90f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Cylinder("primary", new Vector3(0, top - 0.02f, 0), new Vector3(0, top + 0.28f, -0.04f), hw * 0.54f, hw * 0.28f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Cylinder("primary", new Vector3(0, top + 0.26f, -0.04f), new Vector3(0.05f, top + 0.52f, -0.14f), hw * 0.28f, 0.015f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Cylinder("gold", new Vector3(0, top - 0.01f, 0), new Vector3(0, top + 0.06f, 0), hw * 0.56f, hw * 0.52f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Pirata", b =>
        {
            b.SuperBox("dark", new Vector3(0, top + 0.04f, -0.01f), new Vector3(hw * 1.48f, 0.24f, hd * 0.92f), 0.82f, taperTop: new Vector2(1.12f, 0.85f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("gold", new Vector3(0, top + 0.14f, -0.01f), new Vector3(hw * 1.50f, 0.045f, hd * 0.94f), 0.7f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("white", new Vector3(0, top + 0.05f, hd * 0.47f), new Vector3(0.09f, 0.09f, 0.03f), 0.85f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Astronauta", b =>
        {
            // Casco espacial abierto al frente con marco de visor y collarín
            b.SuperBox("white", new Vector3(0, top - 0.01f, -0.04f), new Vector3(hw + 0.22f, hh * 0.62f, hd + 0.16f), 0.9f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("white", new Vector3(0, hy + 0.02f, -hd * 0.24f), new Vector3(hw + 0.22f, hh + 0.14f, hd * 0.78f), 0.88f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("magic", new Vector3(0, hy + 0.02f, hd * 0.5f + 0.03f), new Vector3(hw * 0.78f, hh * 0.44f, 0.04f), 0.8f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Torus("accent", new Vector3(0, s.NeckY + 0.03f, 0), hw * 0.58f, 0.048f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Chef", b =>
        {
            b.Cylinder("white", new Vector3(0, top - 0.05f, 0), new Vector3(0, top + 0.12f, 0), hw * 0.54f, hw * 0.56f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("white", new Vector3(0, top + 0.22f, 0), new Vector3(hw * 1.18f, 0.26f, hd * 1.12f), 0.95f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Corona", b =>
        {
            b.Cylinder("gold", new Vector3(0, top - 0.03f, 0), new Vector3(0, top + 0.08f, 0), hw * 0.46f, hw * 0.52f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat, uSeg: 16);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                Vector3 p0 = new(Mathf.Cos(a) * hw * 0.46f, top + 0.07f, Mathf.Sin(a) * hd * 0.46f);
                b.Cylinder("gold", p0, p0 + Vector3.up * 0.13f, 0.042f, 0.008f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat, uSeg: 8);
                b.SuperBox("accent", p0 + Vector3.up * 0.13f, Vector3.one * 0.035f, 0.95f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            }
        });

        add("Cabeza_Ninja", b =>
        {
            b.SuperBox("primary", new Vector3(0, hy + 0.05f, -0.02f), new Vector3(hw + 0.12f, hh + 0.13f, hd + 0.11f), 0.85f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.Torus("accent", new Vector3(0, top - 0.09f, -0.01f), hw * 0.60f, 0.035f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("accent", new Vector3(0.08f, top - 0.12f, -hd * 0.62f), new Vector3(0.07f, 0.22f, 0.03f), 0.6f, euler: new Vector3(28, 0, -25), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            b.SuperBox("accent", new Vector3(-0.08f, top - 0.14f, -hd * 0.62f), new Vector3(0.06f, 0.20f, 0.03f), 0.6f, euler: new Vector3(32, 0, 22), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
        });

        add("Cabeza_Orejas", b =>
        {
            b.Torus("accent", new Vector3(0, top - 0.06f, 0), hw * 0.50f, 0.028f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            foreach (int side in new[] { -1, 1 })
            {
                b.SuperBox("white", new Vector3(side * hw * 0.28f, top + 0.18f, 0), new Vector3(0.09f, 0.34f, 0.055f), 0.94f, euler: new Vector3(0, 0, -side * 10f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
                b.SuperBox("cheek", new Vector3(side * hw * 0.28f, top + 0.18f, 0.02f), new Vector3(0.045f, 0.24f, 0.025f), 0.94f, euler: new Vector3(0, 0, -side * 10f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            }
        });

        add("Cabeza_Cuernos", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 p0 = new(side * hw * 0.34f, top - 0.04f, 0.02f);
                Vector3 p1 = new(side * hw * 0.56f, top + 0.12f, 0.04f);
                Vector3 p2 = new(side * hw * 0.48f, top + 0.26f, 0.10f);
                b.Cylinder("accent", p0, p1, 0.06f, 0.038f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
                b.Cylinder("gold", p1, p2, 0.038f, 0.008f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Hat);
            }
        });
    }

    // ---------------------------------------------------------------- Cara
    static void BuildFaceAccessories(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float hw = s.HeadSize.x, hd = s.HeadSize.z;
        float hy = s.HeadCenterY, eyeZ = hd * 0.5f + 0.028f, eyeX = hw * 0.21f;

        add("Cara_GafasSol", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                b.SuperBox("dark", new Vector3(side * eyeX, hy + 0.01f, eyeZ), new Vector3(hw * 0.35f, 0.09f, 0.032f), 0.65f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
                b.SuperBox("dark", new Vector3(side * (hw * 0.5f + 0.01f), hy + 0.02f, hd * 0.16f), new Vector3(0.02f, 0.022f, hd * 0.55f), 0.5f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
            }
            b.SuperBox("dark", new Vector3(0, hy + 0.03f, eyeZ), new Vector3(hw * 0.22f, 0.022f, 0.025f), 0.5f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_Antifaz", b =>
        {
            b.SuperBox("accent", new Vector3(0, hy + 0.015f, eyeZ - 0.008f), new Vector3(hw * 0.92f, 0.11f, 0.035f), 0.85f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_GafasRedondas", b =>
        {
            foreach (int side in new[] { -1, 1 })
                b.Torus("gold", new Vector3(side * eyeX, hy + 0.01f, eyeZ), 0.055f, 0.012f, new Vector3(90, 0, 0), bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", new Vector3(0, hy + 0.02f, eyeZ), new Vector3(hw * 0.20f, 0.014f, 0.014f), 0.5f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_Bigote", b =>
        {
            foreach (int side in new[] { -1, 1 })
                b.SuperBox("hair", new Vector3(side * 0.065f, hy - 0.065f, eyeZ), new Vector3(0.14f, 0.045f, 0.04f), 0.9f, euler: new Vector3(0, 0, -side * 14f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_Barba", b =>
        {
            b.SuperBox("hair", new Vector3(0, hy - s.HeadSize.y * 0.36f, hd * 0.32f), new Vector3(hw * 0.72f, s.HeadSize.y * 0.56f, hd * 0.42f), 0.88f, taperBottom: new Vector2(0.55f, 0.75f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
            foreach (int side in new[] { -1, 1 })
                b.SuperBox("hair", new Vector3(side * 0.065f, hy - 0.06f, eyeZ), new Vector3(0.14f, 0.045f, 0.04f), 0.9f, euler: new Vector3(0, 0, -side * 12f), bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_Parche", b =>
        {
            b.SuperBox("dark", new Vector3(eyeX, hy + 0.015f, eyeZ), new Vector3(0.09f, 0.08f, 0.025f), 0.85f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.Torus("dark", new Vector3(0, hy + 0.02f, 0), hw * 0.54f, 0.014f, new Vector3(12, 0, -14), bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Cara_VisorCyber", b =>
        {
            b.SuperBox("magic", new Vector3(0, hy + 0.015f, eyeZ + 0.005f), new Vector3(hw * 0.94f, 0.095f, 0.06f), 0.65f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("metal_dark", new Vector3(0, hy + 0.055f, eyeZ), new Vector3(hw * 0.98f, 0.028f, 0.07f), 0.4f, bone: "Head", role: CharacterMeshBuilder.MoldRole.Accessory);
        });
    }

    // ---------------------------------------------------------------- Torso (Prendas moldeables)
    static void BuildTorsoGarments(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float cw = s.ChestW * 0.5f + 0.026f, cd = s.ChestD * 0.5f + 0.026f;
        float ww = s.WaistW * 0.5f + 0.028f, wd = s.WaistD * 0.5f + 0.028f;
        float yBot = s.HipY - 0.06f, yMid = s.ChestY, yTop = s.NeckY - 0.03f;
        float cPad = s.IsCreature ? 0.024f : 0f;

        void TorsoShell(CharacterMeshBuilder b, string cell, float extra = 0f, float drop = 0f)
        {
            float ex = extra + cPad;
            b.Loft(cell, new[]
            {
                (yBot - drop,  ww + ex,         wd + ex,         Vector3.zero),
                (yBot + 0.12f, ww + ex + 0.01f, wd + ex + 0.01f, Vector3.zero),
                (yMid,         cw + ex,         cd + ex,         Vector3.zero),
                (yTop,         cw * 0.74f + ex, cd * 0.74f + ex, Vector3.zero),
            }, uSeg: 20, role: CharacterMeshBuilder.MoldRole.GarmentHem);
        }

        void Sleeves(CharacterMeshBuilder b, string cell, bool longSleeve, float extra = 0.022f)
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.ShoulderX;
                b.SuperBox(cell, new Vector3(x, s.ShoulderY, 0), Vector3.one * ((s.ArmR + extra) * 2.15f), 0.92f,
                    bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Sleeve);
                b.Cylinder(cell, new Vector3(x, s.ShoulderY, 0), new Vector3(x, s.ElbowY + (longSleeve ? 0f : 0.05f), 0),
                    s.ArmR + extra, s.ArmR + extra * 0.85f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Sleeve, vMin: 0.5f, vMax: 1f);
                if (longSleeve)
                    b.Cylinder(cell, new Vector3(x, s.ElbowY, 0), new Vector3(x, s.WristY + 0.03f, 0),
                        s.ArmR + extra * 0.85f, s.ArmR + extra * 0.65f, bone: "LowerArm." + sk, role: CharacterMeshBuilder.MoldRole.Sleeve, vMin: 0f, vMax: 0.5f);
            }
        }

        add("Torso_Camiseta", b =>
        {
            TorsoShell(b, "primary");
            Sleeves(b, "primary", false);
            b.Torus("secondary", new Vector3(0, yTop - 0.01f, 0), cw * 0.56f, 0.024f, role: CharacterMeshBuilder.MoldRole.Sleeve);
        });

        add("Torso_Sudadera", b =>
        {
            TorsoShell(b, "primary", extra: 0.018f, drop: 0.02f);
            Sleeves(b, "primary", true, extra: 0.026f);
            b.SuperBox("primary", new Vector3(0, yTop + 0.04f, -cd * 0.85f - cPad), new Vector3(cw * 1.25f, 0.18f, 0.16f), 0.85f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("secondary", new Vector3(0, yBot + 0.09f, wd + 0.022f + cPad), new Vector3(ww * 1.15f, 0.14f, 0.05f), 0.75f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("white", new Vector3(-0.045f, yTop - 0.09f, cd + 0.026f + cPad), new Vector3(0.02f, 0.12f, 0.02f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("white", new Vector3(0.045f, yTop - 0.09f, cd + 0.026f + cPad), new Vector3(0.02f, 0.12f, 0.02f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
        });

        add("Torso_Chaqueta", b =>
        {
            TorsoShell(b, "secondary");
            b.Loft("primary", new[]
            {
                (yBot - 0.03f, ww + 0.028f + cPad, wd + 0.028f + cPad, Vector3.zero),
                (yMid,         cw + 0.028f + cPad, cd + 0.028f + cPad, Vector3.zero),
                (yTop,         cw * 0.80f + cPad,  cd * 0.80f + cPad,  Vector3.zero),
            }, uSeg: 20, role: CharacterMeshBuilder.MoldRole.GarmentHem);
            foreach (int side in new[] { -1, 1 })
                b.SuperBox("accent", new Vector3(side * cw * 0.34f, yMid + 0.08f, cd + 0.024f + cPad), new Vector3(0.075f, 0.22f, 0.04f), 0.5f,
                    euler: new Vector3(0, 0, side * -16f), role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "primary", true, extra: 0.024f);
        });

        add("Torso_Tunica", b =>
        {
            float tx = cPad + 0.01f;
            b.Loft("primary", new[]
            {
                (yBot - 0.14f, ww + 0.08f + tx, wd + 0.08f + tx, Vector3.zero),
                (yBot + 0.06f, ww + 0.03f + tx, wd + 0.03f + tx, Vector3.zero),
                (yMid,         cw + 0.025f + tx, cd + 0.025f + tx, Vector3.zero),
                (yTop + 0.02f, cw * 0.76f + tx, cd * 0.76f + tx, Vector3.zero),
            }, uSeg: 22, role: CharacterMeshBuilder.MoldRole.GarmentHem);
            b.SuperBox("gold", new Vector3(0, yMid, cd + 0.026f + tx), new Vector3(0.08f, s.TorsoH * 0.85f, 0.03f), 0.4f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "primary", true, extra: 0.032f);
        });

        add("Torso_Armadura", b =>
        {
            TorsoShell(b, "metal", extra: 0.026f);
            b.SuperBox("gold", new Vector3(0, yMid + 0.04f, cd + 0.038f + cPad), new Vector3(cw * 0.45f, 0.16f, 0.04f), 0.45f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("accent", new Vector3(0, yMid + 0.04f, cd + 0.058f + cPad), new Vector3(0.07f, 0.09f, 0.03f), 0.6f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "metal_dark", true, extra: 0.025f);
        });

        add("Torso_TrajeEspacial", b =>
        {
            TorsoShell(b, "white", extra: 0.035f);
            b.SuperBox("metal_dark", new Vector3(0, yMid + 0.02f, cd + 0.052f + cPad), new Vector3(cw * 0.62f, 0.17f, 0.06f), 0.4f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("magic", new Vector3(-0.04f, yMid + 0.02f, cd + 0.084f + cPad), new Vector3(0.045f, 0.045f, 0.02f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("accent", new Vector3(0.04f, yMid + 0.02f, cd + 0.084f + cPad), new Vector3(0.045f, 0.045f, 0.02f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "white", true, extra: 0.032f);
        });

        add("Torso_TrajeElegante", b =>
        {
            TorsoShell(b, "dark", extra: 0.016f);
            b.SuperBox("white", new Vector3(0, yMid + 0.04f, cd + 0.018f + cPad), new Vector3(cw * 0.44f, s.TorsoH * 0.66f, 0.035f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.SuperBox("accent", new Vector3(0, yMid + 0.02f, cd + 0.038f + cPad), new Vector3(0.055f, s.TorsoH * 0.42f, 0.02f), 0.5f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "dark", true, extra: 0.020f);
        });

        add("Torso_ChalecoChef", b =>
        {
            TorsoShell(b, "white", extra: 0.018f, drop: 0.04f);
            foreach (float by in new[] { yMid + 0.08f, yMid, yMid - 0.08f })
            {
                b.SuperBox("dark", new Vector3(-0.06f, by, cd + 0.022f + cPad), Vector3.one * 0.03f, 0.9f, role: CharacterMeshBuilder.MoldRole.Sleeve);
                b.SuperBox("dark", new Vector3(0.06f, by, cd + 0.022f + cPad), Vector3.one * 0.03f, 0.9f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            }
            b.Torus("accent", new Vector3(0, yTop, 0), cw * 0.55f, 0.035f, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "white", true, extra: 0.022f);
        });

        add("Torso_Heroe", b =>
        {
            TorsoShell(b, "primary", extra: 0.016f);
            b.Cylinder("gold", new Vector3(0, yMid + 0.05f, cd + 0.016f + cPad), new Vector3(0, yMid + 0.05f, cd + 0.042f + cPad), 0.085f, 0.085f, uSeg: 6, role: CharacterMeshBuilder.MoldRole.Sleeve);
            b.Cylinder("accent", new Vector3(0, yMid + 0.05f, cd + 0.026f + cPad), new Vector3(0, yMid + 0.05f, cd + 0.052f + cPad), 0.05f, 0.05f, uSeg: 6, role: CharacterMeshBuilder.MoldRole.Sleeve);
            Sleeves(b, "primary", false, extra: 0.020f);
        });
    }

    // ---------------------------------------------------------------- Hombreras
    static void BuildShoulders(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        add("Hombreras_Placas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                b.SuperBox("metal", new Vector3(side * (s.ShoulderX + 0.03f), s.ShoulderY + 0.05f, 0),
                    new Vector3(s.ArmR * 2.8f, 0.16f, s.ArmR * 2.7f), 0.8f, euler: new Vector3(0, 0, -side * 16f), bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
                b.SuperBox("gold", new Vector3(side * (s.ShoulderX + 0.03f), s.ShoulderY + 0.11f, 0),
                    new Vector3(s.ArmR * 2.4f, 0.04f, s.ArmR * 2.5f), 0.6f, euler: new Vector3(0, 0, -side * 16f), bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
            }
        });

        add("Hombreras_Puas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                Vector3 c = new(side * (s.ShoulderX + 0.03f), s.ShoulderY + 0.04f, 0);
                b.SuperBox("metal_dark", c, new Vector3(s.ArmR * 2.6f, 0.14f, s.ArmR * 2.6f), 0.7f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
                b.Cylinder("metal", c + Vector3.up * 0.04f, c + new Vector3(side * 0.08f, 0.19f, 0), 0.038f, 0.005f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
                b.Cylinder("metal", c + Vector3.up * 0.02f, c + new Vector3(side * 0.14f, 0.10f, 0), 0.032f, 0.005f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
            }
        });

        add("Hombreras_Charreteras", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                Vector3 c = new(side * (s.ShoulderX + 0.02f), s.ShoulderY + 0.06f, 0);
                b.SuperBox("gold", c, new Vector3(s.ArmR * 2.5f, 0.06f, s.ArmR * 2.2f), 0.7f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
                b.SuperBox("accent", c + new Vector3(side * 0.06f, -0.05f, 0), new Vector3(0.05f, 0.09f, s.ArmR * 2.0f), 0.5f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
            }
        });

        add("Hombreras_Acolchadas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                b.SuperBox("accent", new Vector3(side * (s.ShoulderX + 0.02f), s.ShoulderY + 0.03f, 0),
                    new Vector3(s.ArmR * 2.9f, 0.18f, s.ArmR * 2.8f), 0.92f, bone: "UpperArm." + sk, role: CharacterMeshBuilder.MoldRole.Shoulder);
            }
        });

        add("Hombreras_Bufanda", b =>
        {
            b.Torus("accent", new Vector3(0, s.NeckY - 0.02f, 0), s.ChestW * 0.34f, 0.065f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Shoulder);
            b.SuperBox("accent", new Vector3(0.10f, s.ChestY + 0.04f, s.ChestD * 0.55f), new Vector3(0.09f, 0.28f, 0.045f), 0.8f, euler: new Vector3(0, 0, 8f), bone: "Chest", role: CharacterMeshBuilder.MoldRole.Shoulder);
        });
    }

    // ---------------------------------------------------------------- Cintura / Faldas
    static void BuildWaistGarments(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float ww = s.WaistW * 0.5f + 0.045f, wd = s.WaistD * 0.5f + 0.045f;
        float y = s.HipY - 0.01f;

        add("Cintura_Cinturon", b =>
        {
            b.SuperBox("leather", new Vector3(0, y, 0), new Vector3(ww * 2f, 0.09f, wd * 2f), 0.55f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
            b.SuperBox("gold", new Vector3(0, y, wd + 0.015f), new Vector3(0.11f, 0.105f, 0.035f), 0.4f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
        });

        add("Cintura_Falda", b =>
        {
            b.Loft("secondary", new[]
            {
                (y - 0.24f, ww + 0.15f, wd + 0.14f, Vector3.zero),
                (y - 0.12f, ww + 0.08f, wd + 0.08f, Vector3.zero),
                (y + 0.03f, ww,         wd,         Vector3.zero),
            }, uSeg: 22, role: CharacterMeshBuilder.MoldRole.Waist);
            b.SuperBox("accent", new Vector3(0, y + 0.03f, 0), new Vector3(ww * 2.04f, 0.055f, wd * 2.04f), 0.6f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
        });

        add("Cintura_Tutu", b =>
        {
            b.Loft("accent", new[]
            {
                (y - 0.11f, ww + 0.24f, wd + 0.24f, Vector3.zero),
                (y - 0.02f, ww + 0.16f, wd + 0.16f, Vector3.zero),
                (y + 0.04f, ww,         wd,         Vector3.zero),
            }, uSeg: 24, role: CharacterMeshBuilder.MoldRole.Waist);
        });

        add("Cintura_Delantal", b =>
        {
            b.SuperBox("white", new Vector3(0, y - 0.16f, wd + 0.015f), new Vector3(ww * 1.55f, 0.36f, 0.035f), 0.65f, taperTop: new Vector2(0.8f, 1f), role: CharacterMeshBuilder.MoldRole.Waist);
            b.SuperBox("white", new Vector3(0, y + 0.03f, 0), new Vector3(ww * 2.02f, 0.05f, wd * 2.02f), 0.55f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
        });

        add("Cintura_CinturonHeroe", b =>
        {
            b.SuperBox("gold", new Vector3(0, y, 0), new Vector3(ww * 2.04f, 0.095f, wd * 2.04f), 0.5f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
            b.SuperBox("accent", new Vector3(0, y, wd + 0.02f), new Vector3(0.13f, 0.12f, 0.04f), 0.6f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
            foreach (int side in new[] { -1, 1 })
                b.SuperBox("leather", new Vector3(side * (ww + 0.02f), y - 0.01f, 0.04f), new Vector3(0.06f, 0.10f, 0.10f), 0.6f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
        });

        add("Cintura_Flotador", b =>
        {
            b.Torus("gold", new Vector3(0, y, 0), Mathf.Max(ww, wd) + 0.07f, 0.095f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
            b.SuperBox("gold", new Vector3(0, y + 0.12f, wd + 0.16f), Vector3.one * 0.12f, 0.92f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
            b.Cylinder("accent", new Vector3(0, y + 0.11f, wd + 0.21f), new Vector3(0, y + 0.10f, wd + 0.29f), 0.035f, 0.01f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Waist);
        });
    }

    // ---------------------------------------------------------------- Piernas
    static void BuildPants(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float ww = s.WaistW * 0.49f + 0.022f, wd = s.WaistD * 0.49f + 0.022f;

        void Pelvis(CharacterMeshBuilder b, string cell) =>
            b.SuperBox(cell, new Vector3(0, s.HipY - 0.03f, 0), new Vector3(ww * 2f, 0.17f, wd * 2f), 0.8f, bone: "Hips", role: CharacterMeshBuilder.MoldRole.Pants, lockBottom: true);

        add("Piernas_Base", b => Pelvis(b, "secondary"));

        add("Piernas_Pantalon", b =>
        {
            Pelvis(b, "secondary");
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.Cylinder("secondary", new Vector3(x, s.HipJointY + 0.03f, 0), new Vector3(x, s.KneeY, 0), s.LegR + 0.026f, s.LegR + 0.022f, bone: "UpperLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants, vMin: 0.5f, vMax: 1f);
                b.Cylinder("secondary", new Vector3(x, s.KneeY + 0.02f, 0), new Vector3(x, s.AnkleY + 0.03f, 0), s.LegR + 0.022f, s.LegR + 0.018f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants, vMin: 0f, vMax: 0.5f);
            }
        });

        add("Piernas_Bermudas", b =>
        {
            Pelvis(b, "secondary");
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.Cylinder("secondary", new Vector3(x, s.HipJointY + 0.03f, 0), new Vector3(x, s.KneeY + 0.02f, 0), s.LegR + 0.034f, s.LegR + 0.030f, bone: "UpperLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants);
            }
        });

        add("Piernas_Mallas", b =>
        {
            Pelvis(b, "dark");
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.Cylinder("dark", new Vector3(x, s.HipJointY + 0.03f, 0), new Vector3(x, s.KneeY, 0), s.LegR + 0.022f, s.LegR + 0.018f, bone: "UpperLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants, vMin: 0.5f, vMax: 1f);
                b.Cylinder("dark", new Vector3(x, s.KneeY + 0.02f, 0), new Vector3(x, s.AnkleY + 0.02f, 0), s.LegR + 0.018f, s.LegR + 0.015f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants, vMin: 0f, vMax: 0.5f);
                b.SuperBox("accent", new Vector3(x, s.KneeY, s.LegR + 0.020f), new Vector3(s.LegR * 1.4f, 0.08f, 0.04f), 0.7f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants);
            }
        });

        add("Piernas_Grebas", b =>
        {
            Pelvis(b, "metal_dark");
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.Cylinder("metal_dark", new Vector3(x, s.HipJointY + 0.03f, 0), new Vector3(x, s.KneeY, 0), s.LegR + 0.018f, s.LegR + 0.014f, bone: "UpperLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants);
                b.SuperBox("metal", new Vector3(x, (s.KneeY + s.AnkleY) * 0.5f, 0.01f), new Vector3(s.LegR * 2.3f, s.KneeY - s.AnkleY, s.LegR * 2.3f), 0.6f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants);
                b.SuperBox("gold", new Vector3(x, s.KneeY + 0.01f, s.LegR + 0.02f), new Vector3(s.LegR * 1.6f, 0.09f, 0.05f), 0.6f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Pants);
            }
        });
    }

    // ---------------------------------------------------------------- Calzado
    static void BuildFootwear(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        add("Calzado_Descalzo", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                b.SuperBox(s.IsRobot ? "metal" : "skin", new Vector3(side * s.LegX, s.FootH * 0.45f, s.FootLen * 0.16f),
                    new Vector3(s.FootW * 0.9f, s.FootH * 0.85f, s.FootLen * 0.88f), 0.88f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
            }
        });

        add("Calzado_Zapatillas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.SuperBox("white", new Vector3(x, 0.026f, s.FootLen * 0.18f), new Vector3(s.FootW * 1.06f, 0.052f, s.FootLen * 1.04f), 0.55f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.SuperBox("boots", new Vector3(x, s.FootH * 0.62f, s.FootLen * 0.14f), new Vector3(s.FootW, s.FootH * 0.92f, s.FootLen * 0.96f), 0.88f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.SuperBox("white", new Vector3(x, s.FootH + 0.01f, s.FootLen * 0.20f), new Vector3(s.FootW * 0.72f, 0.045f, 0.08f), 0.7f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
            }
        });

        add("Calzado_Botas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.SuperBox("boots", new Vector3(x, s.FootH * 0.52f, s.FootLen * 0.18f), new Vector3(s.FootW * 1.08f, s.FootH * 1.04f, s.FootLen * 1.04f), 0.85f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.Cylinder("boots", new Vector3(x, s.AnkleY, 0), new Vector3(x, s.AnkleY + 0.17f, 0), s.LegR + 0.026f, s.LegR + 0.035f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.Torus("leather", new Vector3(x, s.AnkleY + 0.17f, 0), s.LegR + 0.036f, 0.024f, bone: "LowerLeg." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
            }
        });

        add("Calzado_BotasHierro", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.SuperBox("metal", new Vector3(x, s.FootH * 0.56f, s.FootLen * 0.18f), new Vector3(s.FootW * 1.14f, s.FootH * 1.12f, s.FootLen * 1.08f), 0.5f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.SuperBox("gold", new Vector3(x, s.FootH * 0.56f, s.FootLen * 0.58f), new Vector3(s.FootW * 0.9f, s.FootH * 0.7f, 0.07f), 0.6f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
            }
        });

        add("Calzado_Pantuflas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sk = side < 0 ? "L" : "R";
                float x = side * s.LegX;
                b.SuperBox("cheek", new Vector3(x, s.FootH * 0.55f, s.FootLen * 0.18f), new Vector3(s.FootW * 1.16f, s.FootH * 1.12f, s.FootLen * 1.10f), 0.94f, bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.SuperBox("white", new Vector3(x - 0.03f, s.FootH + 0.04f, s.FootLen * 0.36f), new Vector3(0.045f, 0.10f, 0.03f), 0.9f, euler: new Vector3(16, 0, 0), bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
                b.SuperBox("white", new Vector3(x + 0.03f, s.FootH + 0.04f, s.FootLen * 0.36f), new Vector3(0.045f, 0.10f, 0.03f), 0.9f, euler: new Vector3(16, 0, 0), bone: "Foot." + sk, role: CharacterMeshBuilder.MoldRole.Footwear);
            }
        });
    }

    // ---------------------------------------------------------------- Espalda
    static void BuildBackpieces(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        float backZ = -(s.ChestD * 0.5f + 0.04f);

        add("Espalda_Capa", b =>
        {
            b.CapePanel("accent", s.NeckY - 0.03f, s.HipY - 0.20f, s.ChestW * 0.92f, s.ChestW * 1.28f, backZ - 0.02f, 0.14f, 0.032f, role: CharacterMeshBuilder.MoldRole.Cape);
            b.SuperBox("gold", new Vector3(-s.ChestW * 0.24f, s.NeckY - 0.04f, s.ChestD * 0.42f), Vector3.one * 0.055f, 0.9f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", new Vector3(s.ChestW * 0.24f, s.NeckY - 0.04f, s.ChestD * 0.42f), Vector3.one * 0.055f, 0.9f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Espalda_Mochila", b =>
        {
            b.SuperBox("accent", new Vector3(0, s.ChestY, backZ - 0.10f), new Vector3(s.ChestW * 0.72f, s.TorsoH * 0.70f, 0.20f), 0.78f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("secondary", new Vector3(0, s.ChestY - 0.06f, backZ - 0.20f), new Vector3(s.ChestW * 0.54f, s.TorsoH * 0.32f, 0.07f), 0.75f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Espalda_Jetpack", b =>
        {
            b.SuperBox("metal_dark", new Vector3(0, s.ChestY, backZ - 0.07f), new Vector3(s.ChestW * 0.62f, s.TorsoH * 0.55f, 0.10f), 0.55f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 0.11f;
                b.Cylinder("metal", new Vector3(x, s.HipY + 0.06f, backZ - 0.12f), new Vector3(x, s.NeckY - 0.05f, backZ - 0.12f), 0.085f, 0.085f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
                b.Cylinder("accent", new Vector3(x, s.NeckY - 0.05f, backZ - 0.12f), new Vector3(x, s.NeckY + 0.05f, backZ - 0.12f), 0.085f, 0.01f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
                b.Cylinder("magic", new Vector3(x, s.HipY + 0.06f, backZ - 0.12f), new Vector3(x, s.HipY - 0.10f, backZ - 0.12f), 0.06f, 0.008f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            }
        });

        add("Espalda_Alas", b =>
        {
            foreach (int side in new[] { -1, 1 })
            {
                b.SuperBox("white", new Vector3(side * (s.ChestW * 0.45f + 0.14f), s.ChestY + 0.14f, backZ - 0.09f), new Vector3(0.42f, 0.24f, 0.045f), 0.88f,
                    euler: new Vector3(0, -side * 22f, side * 18f), bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
                b.SuperBox("white", new Vector3(side * (s.ChestW * 0.40f + 0.10f), s.ChestY - 0.04f, backZ - 0.09f), new Vector3(0.30f, 0.18f, 0.045f), 0.88f,
                    euler: new Vector3(0, -side * 22f, side * 8f), bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            }
        });

        add("Espalda_Caparazon", b =>
        {
            b.SuperBox("primary", new Vector3(0, s.ChestY - 0.04f, backZ - 0.09f), new Vector3(s.ChestW * 0.92f, s.TorsoH * 0.86f, 0.26f), 0.9f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("secondary", new Vector3(0, s.ChestY - 0.04f, backZ - 0.03f), new Vector3(s.ChestW * 1.02f, s.TorsoH * 0.94f, 0.12f), 0.9f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Espalda_Katana", b =>
        {
            b.Cylinder("dark", new Vector3(-0.22f, s.HipY - 0.04f, backZ - 0.06f), new Vector3(0.26f, s.NeckY + 0.22f, backZ - 0.08f), 0.028f, 0.028f, bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", new Vector3(0.20f, s.NeckY + 0.12f, backZ - 0.08f), new Vector3(0.08f, 0.08f, 0.03f), 0.7f, euler: new Vector3(0, 0, -40f), bone: "Chest", role: CharacterMeshBuilder.MoldRole.Accessory);
        });
    }

    // ---------------------------------------------------------------- Mano (Mano derecha Hand.R)
    static void BuildHandProps(RigSpec s, Action<string, Action<CharacterMeshBuilder>> add)
    {
        Vector3 hr = new(s.ShoulderX, s.WristY - s.HandR * 0.75f, 0.04f);

        add("Mano_Espada", b =>
        {
            b.Cylinder("leather", hr + new Vector3(0, 0, -0.05f), hr + new Vector3(0, 0, 0.09f), 0.022f, 0.022f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", hr + new Vector3(0, 0, 0.11f), new Vector3(0.18f, 0.045f, 0.04f), 0.6f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("metal", hr + new Vector3(0, 0, 0.39f), new Vector3(0.065f, 0.026f, 0.54f), 0.5f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Mano_Varita", b =>
        {
            b.Cylinder("wood", hr + new Vector3(0, 0, -0.08f), hr + new Vector3(0, 0, 0.45f), 0.02f, 0.016f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("magic", hr + new Vector3(0, 0, 0.50f), Vector3.one * 0.11f, 0.92f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.Torus("gold", hr + new Vector3(0, 0, 0.44f), 0.04f, 0.015f, new Vector3(90, 0, 0), bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Mano_Martillo", b =>
        {
            b.Cylinder("wood", hr + new Vector3(0, 0, -0.06f), hr + new Vector3(0, 0, 0.44f), 0.024f, 0.024f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("accent", hr + new Vector3(0, 0, 0.46f), new Vector3(0.28f, 0.17f, 0.17f), 0.78f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", hr + new Vector3(0.14f, 0, 0.46f), new Vector3(0.035f, 0.19f, 0.19f), 0.7f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("gold", hr + new Vector3(-0.14f, 0, 0.46f), new Vector3(0.035f, 0.19f, 0.19f), 0.7f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Mano_Sarten", b =>
        {
            b.Cylinder("dark", hr + new Vector3(0, 0, -0.02f), hr + new Vector3(0, 0, 0.24f), 0.02f, 0.02f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.Cylinder("metal_dark", hr + new Vector3(0, -0.02f, 0.39f), hr + new Vector3(0, 0.03f, 0.39f), 0.17f, 0.18f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Mano_Laser", b =>
        {
            b.SuperBox("white", hr + new Vector3(0, 0.04f, 0.05f), new Vector3(0.05f, 0.11f, 0.06f), 0.6f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.Cylinder("metal", hr + new Vector3(0, 0.09f, -0.02f), hr + new Vector3(0, 0.09f, 0.26f), 0.042f, 0.028f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("magic", hr + new Vector3(0, 0.09f, 0.27f), Vector3.one * 0.055f, 0.92f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });

        add("Mano_Microfono", b =>
        {
            b.Cylinder("dark", hr + new Vector3(0, 0, -0.02f), hr + new Vector3(0, 0, 0.22f), 0.024f, 0.032f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
            b.SuperBox("metal", hr + new Vector3(0, 0, 0.26f), Vector3.one * 0.11f, 0.95f, bone: "Hand.R", role: CharacterMeshBuilder.MoldRole.Accessory);
        });
    }

    // ---------------------------------------------------------------- Animaciones
    static RuntimeAnimatorController BuildAnimatorController(RigSpec s, string ctrlPath, Transform armRoot, bool hasTail)
    {
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var sm = ctrl.layers[0].stateMachine;

        var path = new Dictionary<string, string>();
        foreach (var t in armRoot.GetComponentsInChildren<Transform>(true))
            path[t.name] = AnimationUtility.CalculateTransformPath(t, armRoot.parent);

        AnimatorState AddClipState(string name, bool loop, (float t, Dictionary<string, Vector3> rot, float? hipY)[] keys)
        {
            var clip = new AnimationClip { name = name };
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var boneNames = new HashSet<string>();
            foreach (var k in keys) foreach (var b in k.rot.Keys) boneNames.Add(b);

            foreach (var bn in boneNames)
            {
                if (!path.TryGetValue(bn, out string p)) continue;
                var cx = new AnimationCurve();
                var cy = new AnimationCurve();
                var cz = new AnimationCurve();
                var cw = new AnimationCurve();
                foreach (var k in keys)
                {
                    Vector3 e = k.rot.TryGetValue(bn, out var v) ? v : Vector3.zero;
                    Quaternion q = Quaternion.Euler(e);
                    cx.AddKey(k.t, q.x); cy.AddKey(k.t, q.y); cz.AddKey(k.t, q.z); cw.AddKey(k.t, q.w);
                }
                clip.SetCurve(p, typeof(Transform), "localRotation.x", cx);
                clip.SetCurve(p, typeof(Transform), "localRotation.y", cy);
                clip.SetCurve(p, typeof(Transform), "localRotation.z", cz);
                clip.SetCurve(p, typeof(Transform), "localRotation.w", cw);
            }

            if (keys.Any(k => k.hipY.HasValue) && path.TryGetValue("Hips", out string hp))
            {
                var py = new AnimationCurve();
                foreach (var k in keys) py.AddKey(k.t, s.HipY + (k.hipY ?? 0f));
                clip.SetCurve(hp, typeof(Transform), "localPosition.y", py);
            }

            clip.EnsureQuaternionContinuity();
            AssetDatabase.AddObjectToAsset(clip, ctrlPath);
            var st = sm.AddState(name);
            st.motion = clip;
            return st;
        }

        Dictionary<string, Vector3> Pose(params (string b, Vector3 e)[] pairs)
        {
            var d = new Dictionary<string, Vector3>();
            foreach (var (b, e) in pairs) d[b] = e;
            return d;
        }

        Dictionary<string, Vector3> Mirror(Dictionary<string, Vector3> src)
        {
            var d = new Dictionary<string, Vector3>();
            foreach (var kv in src)
            {
                string nk = kv.Key.EndsWith(".L") ? kv.Key[..^2] + ".R" : kv.Key.EndsWith(".R") ? kv.Key[..^2] + ".L" : kv.Key;
                d[nk] = new Vector3(kv.Value.x, -kv.Value.y, -kv.Value.z);
            }
            return d;
        }

        // Idle
        var i0 = Pose(("UpperArm.L", new Vector3(0, 0, -5)), ("UpperArm.R", new Vector3(0, 0, 5)), ("LowerArm.L", new Vector3(-10, 0, 0)), ("LowerArm.R", new Vector3(-10, 0, 0)));
        var i1 = Pose(("UpperArm.L", new Vector3(0, 0, -9)), ("UpperArm.R", new Vector3(0, 0, 9)), ("LowerArm.L", new Vector3(-16, 0, 0)), ("LowerArm.R", new Vector3(-16, 0, 0)), ("Chest", new Vector3(3, 0, 0)), ("Head", new Vector3(-3, 0, 0)));
        if (hasTail) { i0["Tail1"] = new Vector3(0, 14, 0); i1["Tail1"] = new Vector3(0, -14, 0); }
        var idleState = AddClipState("Idle", true, new[] { (0f, i0, (float?)0f), (0.9f, i1, (float?)-0.014f), (1.8f, i0, (float?)0f) });
        sm.defaultState = idleState;

        // Walk
        var w0 = Pose(("UpperLeg.L", new Vector3(-28, 0, 0)), ("LowerLeg.L", new Vector3(8, 0, 0)), ("UpperLeg.R", new Vector3(24, 0, 0)), ("LowerLeg.R", new Vector3(30, 0, 0)),
            ("UpperArm.L", new Vector3(24, 0, -6)), ("UpperArm.R", new Vector3(-24, 0, 6)), ("LowerArm.L", new Vector3(-14, 0, 0)), ("LowerArm.R", new Vector3(-22, 0, 0)),
            ("Chest", new Vector3(4, 7, 0)), ("Head", new Vector3(-2, -6, 0)));
        var w1 = Pose(("UpperLeg.L", new Vector3(-6, 0, 0)), ("LowerLeg.L", new Vector3(5, 0, 0)), ("UpperLeg.R", new Vector3(-14, 0, 0)), ("LowerLeg.R", new Vector3(48, 0, 0)),
            ("UpperArm.L", new Vector3(4, 0, -6)), ("UpperArm.R", new Vector3(-4, 0, 6)), ("LowerArm.L", new Vector3(-16, 0, 0)), ("LowerArm.R", new Vector3(-16, 0, 0)),
            ("Chest", new Vector3(4, 0, 0)));
        if (hasTail) { w0["Tail1"] = new Vector3(0, 20, 0); w1["Tail1"] = new Vector3(0, 0, 0); }
        AddClipState("Walk", true, new[] { (0f, w0, (float?)0f), (0.25f, w1, (float?)0.03f), (0.5f, Mirror(w0), (float?)0f), (0.75f, Mirror(w1), (float?)0.03f), (1f, w0, (float?)0f) });

        // Run
        var r0 = Pose(("UpperLeg.L", new Vector3(-48, 0, 0)), ("LowerLeg.L", new Vector3(22, 0, 0)), ("UpperLeg.R", new Vector3(34, 0, 0)), ("LowerLeg.R", new Vector3(68, 0, 0)),
            ("UpperArm.L", new Vector3(48, 0, -10)), ("UpperArm.R", new Vector3(-54, 0, 10)), ("LowerArm.L", new Vector3(-72, 0, 0)), ("LowerArm.R", new Vector3(-78, 0, 0)),
            ("Chest", new Vector3(13, 9, 0)), ("Head", new Vector3(-9, -7, 0)));
        var r1 = Pose(("UpperLeg.L", new Vector3(-14, 0, 0)), ("LowerLeg.L", new Vector3(16, 0, 0)), ("UpperLeg.R", new Vector3(-30, 0, 0)), ("LowerLeg.R", new Vector3(88, 0, 0)),
            ("UpperArm.L", new Vector3(8, 0, -10)), ("UpperArm.R", new Vector3(-8, 0, 10)), ("LowerArm.L", new Vector3(-74, 0, 0)), ("LowerArm.R", new Vector3(-74, 0, 0)),
            ("Chest", new Vector3(13, 0, 0)), ("Head", new Vector3(-9, 0, 0)));
        AddClipState("Run", true, new[] { (0f, r0, (float?)-0.015f), (0.16f, r1, (float?)0.065f), (0.32f, Mirror(r0), (float?)-0.015f), (0.48f, Mirror(r1), (float?)0.065f), (0.64f, r0, (float?)-0.015f) });

        // Jump
        var jc = Pose(("UpperLeg.L", new Vector3(-44, 0, 0)), ("UpperLeg.R", new Vector3(-44, 0, 0)), ("LowerLeg.L", new Vector3(82, 0, 0)), ("LowerLeg.R", new Vector3(82, 0, 0)),
            ("UpperArm.L", new Vector3(36, 0, -10)), ("UpperArm.R", new Vector3(36, 0, 10)), ("Chest", new Vector3(14, 0, 0)));
        var ju = Pose(("UpperArm.L", new Vector3(-145, 0, -16)), ("UpperArm.R", new Vector3(-145, 0, 16)), ("LowerLeg.L", new Vector3(14, 0, 0)), ("LowerLeg.R", new Vector3(14, 0, 0)), ("Chest", new Vector3(-6, 0, 0)));
        AddClipState("Jump", false, new[] { (0f, i0, (float?)0f), (0.18f, jc, (float?)-0.12f), (0.38f, ju, (float?)0.22f), (0.72f, jc, (float?)-0.08f), (0.95f, i0, (float?)0f) });

        // Dance
        var d0 = Pose(("Chest", new Vector3(0, 12, -10)), ("Head", new Vector3(0, -8, 12)),
            ("UpperArm.L", new Vector3(-35, 0, -68)), ("UpperArm.R", new Vector3(20, 0, 58)), ("LowerArm.L", new Vector3(-65, 0, 0)), ("LowerArm.R", new Vector3(-65, 0, 0)),
            ("UpperLeg.L", new Vector3(-18, 0, 0)), ("LowerLeg.L", new Vector3(32, 0, 0)));
        var d1 = Pose(("UpperArm.L", new Vector3(-10, 0, -38)), ("UpperArm.R", new Vector3(-10, 0, 38)), ("LowerArm.L", new Vector3(-55, 0, 0)), ("LowerArm.R", new Vector3(-55, 0, 0)));
        AddClipState("Dance", true, new[] { (0f, d0, (float?)-0.04f), (0.32f, d1, (float?)0.03f), (0.64f, Mirror(d0), (float?)-0.04f), (0.96f, d1, (float?)0.03f), (1.28f, d0, (float?)-0.04f) });

        // Victory
        var v0 = Pose(("UpperArm.L", new Vector3(0, 0, -150)), ("UpperArm.R", new Vector3(0, 0, 150)), ("Head", new Vector3(-10, 0, 0)));
        var v1 = Pose(("UpperArm.L", new Vector3(0, 0, -162)), ("UpperArm.R", new Vector3(0, 0, 162)), ("UpperLeg.L", new Vector3(-20, 0, 0)), ("UpperLeg.R", new Vector3(-20, 0, 0)), ("LowerLeg.L", new Vector3(32, 0, 0)), ("LowerLeg.R", new Vector3(32, 0, 0)), ("Head", new Vector3(-14, 0, 0)));
        AddClipState("Victory", true, new[] { (0f, v0, (float?)0f), (0.28f, v1, (float?)0.14f), (0.56f, v0, (float?)0f), (0.84f, v1, (float?)0.14f), (1.12f, v0, (float?)0f) });

        // Attack
        var a0 = Pose(("UpperArm.R", new Vector3(-150, 0, 12)), ("LowerArm.R", new Vector3(-35, 0, 0)), ("UpperArm.L", new Vector3(-25, 0, -12)), ("Chest", new Vector3(-6, 26, 0)), ("Head", new Vector3(0, -16, 0)));
        var a1 = Pose(("UpperArm.R", new Vector3(-32, 0, 6)), ("LowerArm.R", new Vector3(-6, 0, 0)), ("UpperArm.L", new Vector3(25, 0, -15)), ("Chest", new Vector3(14, -30, 0)), ("Head", new Vector3(-6, 18, 0)));
        AddClipState("Attack", false, new[] { (0f, i0, (float?)0f), (0.20f, a0, (float?)0f), (0.34f, a1, (float?)-0.035f), (0.52f, a1, (float?)-0.035f), (0.78f, i0, (float?)0f) });

        sm.AddState("Pose T").motion = null;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }
}
#endif
