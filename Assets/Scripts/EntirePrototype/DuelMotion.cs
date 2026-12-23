using System;
using System.Collections;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    public sealed class DuelMotion
    {
        private sealed class Actor
        {
            public readonly SpriteRenderer Renderer;
            public readonly Vector3 Origin, Guard;
            public readonly Quaternion Rotation;
            public readonly Sprite Idle;
            public readonly Color Tint;
            public readonly float Direction;
            public readonly int OriginalOrder;
            private readonly Sprite[] walk;

            public Actor(SpriteRenderer renderer, Sprite[] frames, float direction)
            {
                Renderer = renderer;
                Origin = renderer.transform.localPosition;
                Guard = new Vector3(-direction * 1.14f, Origin.y, Origin.z);
                Rotation = renderer.transform.localRotation;
                Idle = renderer.sprite;
                Tint = renderer.color;
                OriginalOrder = renderer.sortingOrder;
                Direction = direction;
                walk = Array.FindAll(frames, frame => frame.name.Contains("Walk_"));
            }

            public void Pose(Vector3 position, float tilt = 0)
            {
                // Lift a fallen paper figure clear of the board as it rolls onto its side.
                float lift = .29f * Mathf.InverseLerp(35, 83, -tilt);
                Renderer.transform.localPosition = position + Rotation * Vector3.up * lift;
                Renderer.transform.localRotation = Rotation * Quaternion.Euler(0, 0, -Direction * tilt);
            }

            public void Step(float t)
            {
                if (walk.Length > 0) Renderer.sprite = walk[Mathf.FloorToInt(t * walk.Length) % walk.Length];
            }

            public void Reset(Vector3 position)
            {
                Pose(position);
                Renderer.sprite = Idle;
                Renderer.color = Tint;
            }
        }

        private readonly Actor player, npc;
        private readonly float speed;
        private readonly int duelOrder;
        private readonly Sprite[] whirlwind;
        private readonly float impactTime;
        private static readonly float[] FrameStart = BuildTiming();

        // Source GIF: frames 3, 9, 15, 21 and 27 last 50 ms. The others last 40 ms.
        private static float[] BuildTiming()
        {
            var times = new float[33];
            int milliseconds = 0;
            for (int i = 1; i <= 32; i++)
            {
                milliseconds += i % 6 == 3 ? 50 : 40;
                times[i] = milliseconds / 1000f;
            }
            return times;
        }

        public DuelMotion(MeadowEntrance entrance, float speed, Sprite[] frames, int impactFrame)
        {
            if (frames == null || frames.Length != 32 || Array.Exists(frames, frame => !frame))
                throw new ArgumentException("Whirlwind requires the complete 32-frame sheet.", nameof(frames));
            player = new Actor(entrance.player, entrance.cast.playerFrames, 1);
            npc = new Actor(entrance.miniature, entrance.cast.npcFrames, -1);
            duelOrder = Mathf.Max(entrance.host.sortingOrder + 1, player.OriginalOrder, npc.OriginalOrder);
            this.speed = speed;
            whirlwind = frames;
            impactTime = FrameStart[impactFrame - 1];
        }

        public void Restore()
        {
            player.Renderer.sortingOrder = player.OriginalOrder;
            npc.Renderer.sortingOrder = npc.OriginalOrder;
            player.Reset(player.Origin);
            npc.Reset(npc.Origin);
        }

        private IEnumerator Animate(float seconds, Action<float> sample)
        {
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime * speed)
            {
                sample(elapsed / seconds);
                yield return null;
            }
            sample(1);
        }

        public IEnumerator Approach()
        {
            player.Renderer.sortingOrder = npc.Renderer.sortingOrder = duelOrder;
            yield return Animate(.65f, t =>
            {
                float u = Mathf.SmoothStep(0, 1, t);
                player.Step(t);
                npc.Step(t);
                player.Pose(Vector3.Lerp(player.Origin, player.Guard, u));
                npc.Pose(Vector3.Lerp(npc.Origin, npc.Guard, u));
            });
            player.Reset(player.Guard);
            npc.Reset(npc.Guard);
        }

        private void Whirlwind(float seconds)
        {
            int index = Array.BinarySearch(FrameStart, seconds);
            if (index < 0) index = ~index - 1;
            player.Renderer.sprite = whirlwind[Mathf.Clamp(index, 0, whirlwind.Length - 1)];
            float advance = Mathf.InverseLerp(FrameStart[5], impactTime, seconds);
            float retreat = Mathf.InverseLerp(impactTime, FrameStart[30], seconds);
            float distance = Mathf.SmoothStep(0, 1, advance) * (1 - Mathf.SmoothStep(0, 1, retreat));
            player.Pose(Vector3.Lerp(player.Guard, npc.Guard - Vector3.right * .71f, distance));
        }

        public IEnumerator Strike(bool playerAttacks)
        {
            if (playerAttacks)
            {
                yield return Animate(impactTime, t => Whirlwind(t * impactTime));
                yield break;
            }

            var windup = npc.Guard + Vector3.right * .15f;
            var contact = player.Guard + Vector3.right * .61f;
            yield return Animate(.19f, t => npc.Pose(Vector3.Lerp(npc.Guard, windup, t), -12 * t));
            yield return Animate(.22f, t =>
            {
                npc.Step(t);
                var p = Vector3.Lerp(windup, contact, t * t) + Vector3.up * (.45f * t * (1 - t));
                npc.Pose(p, Mathf.Lerp(-12, 17, t));
            });
        }

        public IEnumerator React(Exchange exchange, bool lethal)
        {
            var attacker = exchange.PlayerAttacks ? player : npc;
            var defender = exchange.PlayerAttacks ? npc : player;
            var contact = attacker.Renderer.transform.localPosition;
            float recovery = exchange.PlayerAttacks ? FrameStart[32] - impactTime : .44f;
            float recoil = exchange.Blocked ? .09f : .29f;
            Color flash = exchange.Blocked ? new Color(.3f, .85f, 1) : new Color(1, .35f, .28f);
            yield return Animate(recovery, t =>
            {
                if (exchange.PlayerAttacks) Whirlwind(impactTime + recovery * t);
                else npc.Pose(Vector3.Lerp(contact, npc.Guard, Mathf.SmoothStep(0, 1, t)), 17 * (1 - t));
                float wave = Mathf.Sin(t * Mathf.PI);
                defender.Renderer.color = Color.Lerp(flash, defender.Tint, t * 2);
                float push = lethal ? t : wave;
                defender.Pose(defender.Guard - Vector3.right * (defender.Direction * recoil * push),
                    lethal ? -83 * t * t : -65 * recoil * wave);
            });
            attacker.Reset(attacker.Guard);
            if (lethal)
                yield return Animate(.35f, t => attacker.Pose(attacker.Guard + Vector3.up * (t * (1 - t))));
            else
                defender.Reset(defender.Guard);
        }
    }
}
