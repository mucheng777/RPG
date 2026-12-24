using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 场景体检小工具（只读，不改任何物体）。
/// 用来排查「Hierarchy 里有节点，Scene 视图里什么都看不见，滚轮也动不了」。
/// 最常见的原因：坐标被算成了极大的数值（几万甚至更高），物体全跑到很远的地方，
/// Scene 视图跟着把视野拉到那边，于是近处什么都看不到。
/// </summary>
public static class SceneHealth
{
    // 离原点超过这个距离就当成可疑
    private const float FarThreshold = 2000f;

    [MenuItem("Tools/场景体检/扫描异常物体")]
    private static void Scan()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        // 把场景里所有物体（含未激活）都收集起来
        var all = new List<Transform>();
        foreach (var root in scene.GetRootGameObjects())
            all.AddRange(root.GetComponentsInChildren<Transform>(true));

        var broken = new List<Transform>();  // 坐标或缩放坏掉的
        var tooFar = new List<Transform>();  // 离原点太远的

        foreach (var t in all)
        {
            Vector3 p = t.position;
            Vector3 ls = t.localScale;

            bool positionBad =
                float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) ||
                float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z) ||
                p.sqrMagnitude > 1e12f;

            // 只查 localScale：父节点缩放到 0 时，子物体的 lossyScale 也全是 0，
            // 那些是"结果"不是"原因"，一起报会刷屏。UI 的 RectTransform 不参与检查。
            bool scaleBad = !(t is RectTransform) &&
                (float.IsNaN(ls.x) || float.IsNaN(ls.y) || float.IsNaN(ls.z) ||
                 float.IsInfinity(ls.x) || float.IsInfinity(ls.y) || float.IsInfinity(ls.z) ||
                 Mathf.Abs(ls.x) < 1e-5f || Mathf.Abs(ls.y) < 1e-5f || Mathf.Abs(ls.z) < 1e-5f);

            if (positionBad || scaleBad) broken.Add(t);
            else if (p.magnitude > FarThreshold) tooFar.Add(t);
        }

        // 按离原点的距离从远到近排
        tooFar.Sort((a, b) => b.position.magnitude.CompareTo(a.position.magnitude));

        var sb = new StringBuilder();
        sb.AppendLine($"【场景体检】场景里一共 {all.Count} 个 Transform。");

        if (broken.Count == 0)
        {
            sb.AppendLine("坐标/缩放坏掉的物体：没有。");
        }
        else
        {
            sb.AppendLine($"坐标/缩放坏掉的物体：{broken.Count} 个");
            foreach (var t in broken)
                sb.AppendLine($"   · {GetPath(t)}  位置={t.position}  缩放={t.localScale}");
        }

        if (tooFar.Count == 0)
        {
            sb.AppendLine($"离原点超过 {FarThreshold} 的物体：没有。");
        }
        else
        {
            sb.AppendLine($"离原点超过 {FarThreshold} 的物体：{tooFar.Count} 个，最远的 10 个：");
            for (int i = 0; i < Mathf.Min(10, tooFar.Count); i++)
            {
                var t = tooFar[i];
                sb.AppendLine($"   · {GetPath(t)}  位置={t.position}  距原点 {t.position.magnitude:F0}");
            }
            if (tooFar.Count > 10) sb.AppendLine($"   ……还有 {tooFar.Count - 10} 个");
        }

        Debug.Log(sb.ToString());

        // 优先选中缩放出问题的那个根节点，方便一键修复
        if (broken.Count > 0) Selection.activeTransform = FindZeroScaleRoot(broken[0]);
        else if (tooFar.Count > 0) Selection.activeTransform = tooFar[0];
    }

    /// <summary>重置 Scene 视图：pivot 回原点、Size 恢复、退出 2D 和正交</summary>
    [MenuItem("Tools/场景体检/重置 Scene 视图")]
    private static void ResetSceneView()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null)
        {
            Debug.LogWarning("当前没有打开的 Scene 视图。");
            return;
        }

        view.in2DMode = false;
        view.orthographic = false;
        view.pivot = Vector3.zero;
        view.size = 20f;
        view.rotation = Quaternion.Euler(30f, -45f, 0f);
        view.Repaint();

        Debug.Log("Scene 视图已重置：pivot 回到原点，Size = 20，恢复 3D 视角。");
    }

    /// <summary>把 Scene 视图对准当前选中的物体（等价于在 Scene 视图里按 F）</summary>
    [MenuItem("Tools/场景体检/聚焦选中物体")]
    private static void FrameSelected()
    {
        var view = SceneView.lastActiveSceneView;
        if (view != null) view.FrameSelected();
    }

    /// <summary>
    /// 自动找出场景里飞得最远的那个物体，并选中它的"飞走根节点"。
    /// 之所以要往上找祖先：AI 一般把整片区域建在一个空节点下，
    /// 真正坐标错了的是那一个父节点，选它才能一次性整片搬回来。
    /// </summary>
    [MenuItem("Tools/场景体检/选中远处物体的根节点")]
    private static void SelectDriftedRoot()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        Transform farthest = null;
        float maxDistance = 0f;

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                float d = t.position.magnitude;
                if (d > maxDistance)
                {
                    maxDistance = d;
                    farthest = t;
                }
            }
        }

        if (farthest == null || maxDistance <= FarThreshold)
        {
            Debug.Log($"[场景体检] 没有离原点超过 {FarThreshold} 的物体（最远的是 {maxDistance:F0}）。");
            return;
        }

        Transform drifted = FindDriftedRoot(farthest);
        Selection.activeTransform = drifted;

        Debug.Log($"[场景体检] 最远的物体是 {GetPath(farthest)}，距原点 {maxDistance:F0}。\n" +
                  $"已选中它的飞走根节点：{GetPath(drifted)}（距原点 {drifted.position.magnitude:F0}）。\n" +
                  $"接下来点 Tools → 场景体检 → 把选中物体整体搬到原点。");

        var view = SceneView.lastActiveSceneView;
        if (view != null) view.FrameSelected();
    }

    /// <summary>
    /// 把选中物体连同它所有子物体整体平移到原点附近（保持互相之间的相对位置不变）。
    /// 表现上看就是把整片区域"搬回来"，之前散落的位置关系一点没动。
    /// 支持一次 Ctrl+Z 撤销。
    /// </summary>
    [MenuItem("Tools/场景体检/把选中物体整体搬到原点")]
    private static void MoveSelectionToOrigin()
    {
        var root = Selection.activeTransform;
        if (root == null)
        {
            Debug.LogWarning("请先在 Hierarchy 里选中要搬回来的那个根节点。");
            return;
        }

        // 用包围盒中心当参照：这样搬完以后整片区域是围着原点摊开的
        Vector3 center;
        var renderers = root.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            center = bounds.center;
        }
        else
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            Vector3 sum = Vector3.zero;
            foreach (var t in all) sum += t.position;
            center = all.Length > 0 ? sum / all.Length : root.position;
        }

        if (float.IsNaN(center.x) || float.IsNaN(center.y) || float.IsNaN(center.z) ||
            float.IsInfinity(center.x) || float.IsInfinity(center.y) || float.IsInfinity(center.z))
        {
            Debug.LogError($"找不到可用的位置（算出来的中心是 {center}），说明坐标已经坏掉了。" +
                           "这种情况建议直接删除这片物体重做。");
            return;
        }

        // 防止误选场景里的既有结构（比如 Environment）导致整张地图被搬走
        if (root.parent == null && root.childCount > 1)
        {
            Debug.LogWarning($"注意：你选中的是场景根节点 {root.name}，它有 {root.childCount} 个子物体，" +
                             "搬运会连同这些子物体一起移动。如果搬错了按一次 Ctrl+Z 即可撤销。");
        }

        // 只平移，父子关系和子物体的局部坐标都不动
        Undo.RecordObject(root, "把物体搬回原点");
        root.position -= center;

        Debug.Log($"[场景体检] 已把 {root.name} 整体平移了 {-center}，现在中心在原点附近。");

        // 顺便把视野拉回原点，让你马上能看见
        var view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.in2DMode = false;
            view.orthographic = false;
            view.pivot = Vector3.zero;
            view.size = 20f;
            view.rotation = Quaternion.Euler(30f, -45f, 0f);
            view.Repaint();
        }
    }

    /// <summary>从某个物体往上爬，找到最靠上且位置依然"飞了"的那个祖先</summary>
    private static Transform FindDriftedRoot(Transform t)
    {
        Transform drifted = null;
        var current = t;

        // 只要当前这一层位置还离谱，就继续往上找；
        // 一旦遇到位置正常的父节点就停下，那个父节点的前一层就是要搬的根
        while (current != null && current.position.magnitude > FarThreshold)
        {
            drifted = current;
            current = current.parent;
        }

        return drifted != null ? drifted : t;
    }

    /// <summary>沿父链往上，找到最靠上的那个"缩放为 0"的普通节点</summary>
    private static Transform FindZeroScaleRoot(Transform t)
    {
        Transform result = null;
        var current = t;

        while (current != null)
        {
            if (!(current is RectTransform))
            {
                Vector3 s = current.localScale;
                if (Mathf.Abs(s.x) < 1e-5f || Mathf.Abs(s.y) < 1e-5f || Mathf.Abs(s.z) < 1e-5f)
                    result = current;
            }
            current = current.parent;
        }

        return result != null ? result : t;
    }

    /// <summary>
    /// 把选中的物体（可以多选，连同各自的子物体）里缩放为 0 的节点恢复成 1。
    /// 只动 localScale 带 0 分量的节点，正常物体和 UI 一律不碰。
    /// </summary>
    [MenuItem("Tools/场景体检/把选中物体的缩放恢复成1")]
    private static void RestoreZeroScale()
    {
        // 多选：Hierarchy 里按住 Ctrl 点、按住 Shift 点、或者框选都能拿到全部
        var selected = Selection.transforms;
        if (selected == null || selected.Length == 0)
        {
            Debug.LogWarning("请先在 Hierarchy 里选中要修的物体（可以多选）。");
            return;
        }

        int count = 0;
        // 去重：同时选中父和子时，子物体会被遍历两次
        var visited = new HashSet<Transform>();

        foreach (var root in selected)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t is RectTransform) continue; // UI 不动
                if (!visited.Add(t)) continue;

                Vector3 s = t.localScale;
                if (Mathf.Abs(s.x) < 1e-5f || Mathf.Abs(s.y) < 1e-5f || Mathf.Abs(s.z) < 1e-5f)
                {
                    Undo.RecordObject(t, "恢复缩放为 1");
                    t.localScale = Vector3.one;
                    count++;
                }
            }
        }

        if (count == 0)
        {
            Debug.Log($"[场景体检] 选中的 {selected.Length} 个物体里，没有缩放为 0 的。");
            return;
        }

        Debug.Log($"[场景体检] 已把 {count} 个物体的缩放恢复成 1（涉及 {selected.Length} 个选中根节点）。");

        // 视野拉回到第一个选中的物体，方便直接确认
        var view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.in2DMode = false;
            view.orthographic = false;
            view.pivot = selected[0].position;
            view.size = 20f;
            view.Repaint();
        }
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        var parent = t.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return path;
    }
}
