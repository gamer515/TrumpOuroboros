using System;
using System.Collections;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    [Serializable]
    public sealed class DuelClip
    {
        public Sprite[] frames;
        public TextAsset timing;
        [Min(1)] public int frameMs = 100;
        [Min(1)] public int impactFrame = 4;

        [Serializable]
        private sealed class Window { public int firstFrameOneBased = 1; }
        [Serializable]
        private sealed class Timing
        {
            public int[] frameDurationsMs = null;
            public Window suggestedHitWindow = null;
        }

        public sealed class Sequence
        {
            private readonly Sprite[] frames;
            private readonly float[] starts;
            public float Impact { get; }
            public float Duration => starts[frames.Length];

            public Sequence(DuelClip clip, bool whirlwind = false)
            {
                frames = clip.frames;
                var data = clip.timing ? JsonUtility.FromJson<Timing>(clip.timing.text) : null;
                if (frames.Length == 0 || Array.Exists(frames, f => !f) ||
                    (data != null && data.frameDurationsMs.Length != frames.Length))
                    throw new ArgumentException("Check duel animation sprites and timing.");
                starts = new float[frames.Length + 1];
                int ms = 0;
                for (int i = 0; i < frames.Length; i++)
                {
                    // Whirlwind source GIF holds every sixth frame starting at frame 3.
                    ms += whirlwind ? (i % 6 == 2 ? 50 : 40) : data?.frameDurationsMs[i] ?? clip.frameMs;
                    starts[i + 1] = ms / 1000f;
                }
                int hit = data?.suggestedHitWindow?.firstFrameOneBased ?? clip.impactFrame;
                Impact = starts[Mathf.Clamp(hit - 1, 0, frames.Length - 1)];
            }

            public Sprite At(float seconds)
            {
                int index = Array.BinarySearch(starts, seconds);
                if (index < 0) index = ~index - 1;
                return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
            }
        }
    }

    [Serializable]
    public sealed class JackpotArt
    {
        public Sprite idle;
        public DuelClip punch, groundSlam, whirlwind;
    }

    public sealed class DuelMotion
    {
        private sealed class Actor
        {
            public readonly SpriteRenderer Renderer;
            public readonly Vector3 Origin, Guard;
            public readonly Quaternion Rotation;
            public readonly Sprite Idle;
            public Sprite Stance { get; private set; }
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

            public void SetStance(Sprite sprite)
            {
                Stance = sprite;
                Renderer.sprite = Stance ? Stance : Idle;
            }

            public void Step(float t)
            {
                if (!Stance && walk.Length > 0) Renderer.sprite = walk[Mathf.FloorToInt(t * walk.Length) % walk.Length];
            }

            public void Reset(Vector3 position)
            {
                Pose(position);
                Renderer.sprite = Stance ? Stance : Idle;
                Renderer.color = Tint;
            }
        }

        private readonly Actor player, npc;
        private readonly float speed;
        private readonly int duelOrder;
        private readonly DuelClip.Sequence punch, slam, whirlwind, transform, donkey;
        private readonly JackpotArt jackpot;
        private DuelClip.Sequence powerPunch, powerSlam, powerWhirlwind;
        private DuelClip.Sequence strike;

        public DuelMotion(MeadowEntrance entrance, float speed, DuelClip punch, DuelClip slam,
            DuelClip whirlwind, DuelClip transform, DuelClip donkey, JackpotArt jackpot)
        {
            this.jackpot = jackpot;
            this.punch = new DuelClip.Sequence(punch);
            this.slam = new DuelClip.Sequence(slam);
            this.whirlwind = new DuelClip.Sequence(whirlwind, true);
            this.transform = new DuelClip.Sequence(transform);
            this.donkey = new DuelClip.Sequence(donkey);
            player = new Actor(entrance.player, entrance.cast.playerFrames, 1);
            npc = new Actor(entrance.miniature, entrance.cast.npcFrames, -1);
            duelOrder = Mathf.Max(entrance.host.sortingOrder + 1, player.OriginalOrder, npc.OriginalOrder);
            this.speed = speed;
        }

        public void Restore()
        {
            EndJackpot();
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
                var position = Vector3.Lerp(player.Origin, player.Guard, u);
                if (player.Stance) position.y += .12f * Mathf.Sin(t * Mathf.PI);
                player.Pose(position);
                npc.Pose(Vector3.Lerp(npc.Origin, npc.Guard, u));
            });
            player.Reset(player.Guard);
            npc.Reset(npc.Guard);
        }

        public IEnumerator TransformPlayer()
        {
            yield return Animate(transform.Duration, t => player.Renderer.sprite = transform.At(t * transform.Duration));
            powerPunch = new DuelClip.Sequence(jackpot.punch);
            powerSlam = new DuelClip.Sequence(jackpot.groundSlam);
            powerWhirlwind = new DuelClip.Sequence(jackpot.whirlwind);
            player.SetStance(jackpot.idle);
        }

        // Only change the sprite here. Keep the victory or defeat pose until the next entrance.
        public void EndJackpot()
        {
            if (player.Stance) player.SetStance(null);
        }

        public IEnumerator Strike(Exchange hit, bool useWhirlwind)
        {
            if (!hit.PlayerAttacks) strike = donkey;
            else if (player.Stance) strike = !hit.Special ? powerPunch : useWhirlwind ? powerWhirlwind : powerSlam;
            else strike = !hit.Special ? punch : useWhirlwind ? whirlwind : slam;
            var attacker = hit.PlayerAttacks ? player : npc;
            var defender = hit.PlayerAttacks ? npc : player;
            var contact = defender.Guard - Vector3.right * (attacker.Direction * .71f);
            yield return Animate(strike.Impact, t =>
            {
                attacker.Renderer.sprite = strike.At(t * strike.Impact);
                var position = Vector3.Lerp(attacker.Guard, contact, Mathf.SmoothStep(0, 1, t));
                if (strike == powerSlam) position.y += .52f * Mathf.Sin(t * Mathf.PI);
                attacker.Pose(position);
            });
        }

        public IEnumerator React(Exchange exchange, bool lethal)
        {
            var attacker = exchange.PlayerAttacks ? player : npc;
            var defender = exchange.PlayerAttacks ? npc : player;
            var contact = attacker.Renderer.transform.localPosition;
            float recovery = strike.Duration - strike.Impact;
            float recoil = exchange.Blocked ? .09f : .29f;
            Color flash = exchange.Blocked ? new Color(.3f, .85f, 1) : new Color(1, .35f, .28f);
            yield return Animate(recovery, t =>
            {
                attacker.Renderer.sprite = strike.At(strike.Impact + recovery * t);
                attacker.Pose(Vector3.Lerp(contact, attacker.Guard, Mathf.SmoothStep(0, 1, t)));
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
