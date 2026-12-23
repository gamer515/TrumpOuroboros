using System;
using UnityEngine;

namespace ComboTest.Skeletal
{
    [CreateAssetMenu(menuName = "Combo Test/Character profile")]
    public sealed class CharacterProfile : ScriptableObject
    {
        [Serializable]
        public struct Artwork
        {
            public string slot;
            public Sprite sprite;
        }

        public Artwork[] artwork;
        [Min(.05f)] public float upperArm = .56f, forearm = .45f, knuckles = .29f;
        [Min(.05f)] public float thigh = .4f, shin = .42f;
        [Min(.05f)] public float chestHeight = .51f, neckHeight = .365f;
        [Min(.01f)] public float shoulderWidth = .41f, hipWidth = .27f;
        public float hipDrop = .15f, soleHeight = .365f;
        public Vector2 scarf = new Vector2(-.24f, .255f);
        [Header("Target local anchors (before scaling)")]
        public Vector2 chestPoint = new Vector2(-.23f, .14f);
        public Vector2 headPoint = new Vector2(-.32f, .68f);
        public Vector2 leftGripPoint = new Vector2(.56f, -.77f);
        public Vector2 rightGripPoint = new Vector2(.56f, .77f);
        public Vector2 bodyCenter;
        public Vector2 groundPoint = new Vector2(0, -1.5f);
        [Min(.01f)] public float targetScale = 1;
        public Sprite targetOverride;
    }
}
