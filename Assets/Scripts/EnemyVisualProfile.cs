using UnityEngine;

[CreateAssetMenu(menuName = "DeadHero/Enemy Visual Profile", fileName = "EnemyVisualProfile")]
public class EnemyVisualProfile : ScriptableObject
{
    public RuntimeAnimatorController controller;
    public Sprite defaultSprite;
    public Vector3 scale = Vector3.one;
    public Vector2 colliderOffset;
    public float colliderRadius = 0.5f;
}
