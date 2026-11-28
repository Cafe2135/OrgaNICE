using System.Collections.Generic;
using UnityEngine;

public class StorageGroup : MonoBehaviour
{
    [Tooltip("Assign drawers/shelves in order from Top (index 0) to Bottom.")]
    [SerializeField] private List<SmallStorage> drawers = new List<SmallStorage>();

    public List<SmallStorage> Drawers => drawers;

    public SmallStorage GetAdjacentDrawer(SmallStorage current, int step)
    {
        if (current == null || drawers == null || drawers.Count == 0) return null;

        int currentIndex = drawers.IndexOf(current);
        if (currentIndex == -1) return null;

        int targetIndex = currentIndex + step;
        if (targetIndex < 0 || targetIndex >= drawers.Count) return null;

        return drawers[targetIndex];
    }

    public SmallStorage GetFirstAvailableDrawer()
    {
        if (drawers == null) return null;

        foreach (var drawer in drawers)
        {
            if (drawer != null) return drawer;
        }
        return null;
    }
}