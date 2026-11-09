using UnityEngine;

public enum ArrowHitType { Stick, Bounce }

public class ArrowSurface : MonoBehaviour
{
    public ArrowHitType hitType = ArrowHitType.Stick;
    public AudioClip hitSound;    
}