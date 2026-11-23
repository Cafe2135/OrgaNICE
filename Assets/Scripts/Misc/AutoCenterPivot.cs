using UnityEditor;
using UnityEngine;

public static class AutoCenterPivot
{
    [MenuItem("Tools/Center Pivot on Selected")]
    public static void CenterSelectedPivots()
    {
        GameObject[] selectedObjects = Selection.gameObjects;
        if (selectedObjects.Length == 0)
        {
            Debug.LogWarning("Select one or more objects in the Hierarchy first.");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject obj in selectedObjects)
        {
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;

            // Find the exact visual center of the mesh
            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }

            // Create a new parent positioned at the exact visual center
            GameObject centeredParent = new GameObject(obj.name + "_Centered");
            Undo.RegisterCreatedObjectUndo(centeredParent, "Center Pivot");

            centeredParent.transform.SetParent(obj.transform.parent, true);
            centeredParent.transform.position = combinedBounds.center;
            centeredParent.transform.rotation = Quaternion.identity;

            // Re-parent the mesh underneath without changing its world position
            Undo.SetTransformParent(obj.transform, centeredParent.transform, "Center Pivot");
        }

        Undo.CollapseUndoOperations(undoGroup);
    }
}