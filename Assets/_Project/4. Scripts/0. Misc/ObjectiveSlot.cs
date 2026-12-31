using UnityEngine;

public enum SlotSize { Large, Small }

// A place on the map where an objective can go. Large ones take an outpost or
// a hold objective, small ones a generator. For now it only marks the spot.
public class ObjectiveSlot : MonoBehaviour
{
    public SlotSize size;

    public float Radius => size == SlotSize.Large ? 15f : 5.5f;

    void OnDrawGizmos()
    {
        Gizmos.color = size == SlotSize.Large ? Color.cyan : Color.yellow;
        GizmoDraw.FlatCircle(transform.position, Radius);
    }
}
