using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BaraSetup
{
    const string Folder = "Assets/3dAssets/Hama/";
    const string ControllerPath = Folder + "BaraAnimator.controller";
    const string PrefabPath = "Assets/Prefabs/Pest.prefab";

    [InitializeOnLoadMethod]
    static void OnLoad()
    {
        if (!Application.isBatchMode)
            EditorApplication.delayCall += InstallIfNeeded;
    }

    static void InstallIfNeeded()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null && prefab.transform.Find("BaraVisual") == null) Install();
    }

    static AnimationClip Clip(string name, bool loop)
    {
        string path = Folder + name + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = importer.defaultClipAnimations;
        var clip = clips.Single(c => c.name.Contains(name) || clips.Length == 1);
        clip.loopTime = loop;
        importer.clipAnimations = new[] { clip };
        importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Single(c => c.name == clip.name && c.length > 0f);
    }

    static void Link(AnimatorState from, AnimatorState to, bool attack, bool finish)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = finish;
        transition.exitTime = 1f;
        transition.hasFixedDuration = true;
        transition.duration = 0.05f;
        transition.AddCondition(attack ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, "IsAttacking");
    }

    [MenuItem("Tools/Gatekeeper/Pasang Animasi Bara")]
    public static void Install()
    {
        var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (prefab.transform.Find("BaraVisual") != null) return;
            var walk = Clip("Bara_Walk_Loop", true);
            var windup = Clip("Bara_Walk_to_Attack", false);
            var bite = Clip("Bara_Attack_Loop", true);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                controller.AddParameter("IsAttacking", AnimatorControllerParameterType.Bool);
                var machine = controller.layers[0].stateMachine;
                var a = machine.AddState("Walk", new Vector3(250, 30));
                var b = machine.AddState("Walk to Attack", new Vector3(480, 30));
                var c = machine.AddState("Attack", new Vector3(480, 150));
                a.motion = walk;
                b.motion = windup;
                c.motion = bite;
                machine.defaultState = a;
                Link(a, b, true, false);
                Link(b, c, true, true);
                Link(b, a, false, false);
                Link(c, a, false, false);
            }
            var holder = new GameObject("BaraVisual");
            holder.transform.SetParent(prefab.transform, false);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Bara_Walk_Loop.fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, holder.transform);
            var parts = model.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) throw new InvalidOperationException("FBX Bara tidak memiliki mesh.");
            var bones = model.GetComponentsInChildren<Transform>();
            var head = bones.First(t => t.name == "Head");
            var tail = bones.First(t => t.name == "Abdomen");
            var forward = Vector3.ProjectOnPlane(head.position - tail.position, Vector3.up);
            holder.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(forward));
            Bounds Measure()
            {
                var bounds = parts[0].bounds;
                foreach (var r in parts) bounds.Encapsulate(r.bounds);
                return bounds;
            }
            holder.transform.localScale = Vector3.one * (1.45f / Measure().size.z);
            var box = Measure();
            holder.transform.position -= new Vector3(box.center.x, box.min.y, box.center.z);
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            var enemy = new SerializedObject(prefab.GetComponent<PestEnemy>());
            enemy.FindProperty("baraAnimator").objectReferenceValue = animator;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            foreach (Transform old in prefab.transform)
                if (old != holder.transform && old.GetComponent<Renderer>() != null)
                    old.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath, out bool saved);
            if (!saved) throw new InvalidOperationException("Gagal menyimpan Pest.prefab.");
            AssetDatabase.SaveAssets();
            Debug.Log("Bara siap. Klip (detik): " + walk.length + ", " + windup.length + ", " + bite.length);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
    }
}
