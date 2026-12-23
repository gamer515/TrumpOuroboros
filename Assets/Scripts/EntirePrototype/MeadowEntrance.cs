using System;
using System.Collections.Generic;
using System.Globalization;
using OneWay.Meadow;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    [DisallowMultipleComponent]
    public sealed class MeadowEntrance : MonoBehaviour
    {
        [Serializable]
        public class Cast
        {
            public TextAsset fieldTiming;
            public Sprite[] playerFrames;
            public Sprite[] npcFrames;
            public Sprite hostPortrait;
        }

        [Header("Fixed stage and rotating ground")]
        public MeadowGrassRotation grass;
        public SpriteRenderer player, miniature, host;
        public Cast cast;

        [Header("Board space (X, Z)")]
        public Vector2 playerPosition;
        [Min(.01f)] public float orbitRadius;
        [Tooltip("Clockwise degrees from board right. Negative angles are behind the stage.")]
        public float spawnAngle, arrivalAngle;
        [Min(.01f)] public float playerScale, miniatureScale, hostScale;

        [Header("Timing")]
        [Min(.01f)] public float duration;
        [Tooltip("Shared speed keeps footsteps, turn and travel on the same clock.")]
        [Min(.01f)] public float playbackSpeed = 1;
        [Tooltip("Total grass angle in degrees. Negative reverses the ground.")]
        public float fieldRotation;
        [Tooltip("Seconds of additional easing. The timing file already includes braking.")]
        [Min(0)] public float easeIn, easeOut;
        [Min(0)] public float revealSeconds;

        public bool Playing { get; private set; }

        struct Sample
        {
            public float time, field, orbit;
            public Sprite npc, hero;
            public bool flip;
        }

        Sample[] samples;
        int last, index;
        float elapsed, initialAngle;

        void Awake()
        {
            samples = ReadSamples(cast);
            // The export holds the final pair of idle sprites to the end of the preview.
            last = samples.Length - 1;
            while (last > 1 && SamePose(samples[last - 1], samples[last])) last--;
            player.transform.localPosition = new Vector3(playerPosition.x, 0, playerPosition.y);
            player.transform.localScale = Vector3.one * playerScale;
            miniature.transform.localScale = Vector3.one * miniatureScale;
            host.transform.localScale = Vector3.one * hostScale;
            host.sprite = cast.hostPortrait;
            player.sprite = samples[last].hero;
            miniature.gameObject.SetActive(false);
            FaceOpponent();
        }

        public void Spawn()
        {
            if (Playing || !isActiveAndEnabled) return;
            initialAngle = grass.Angle;
            index = 0;
            elapsed = 0;
            Playing = true;
            miniature.gameObject.SetActive(true);
            Apply(0, 0);
        }

        void Update()
        {
            if (!Playing) return;
            elapsed += Time.deltaTime * playbackSpeed;
            float clock = Mathf.Clamp01(elapsed / duration);
            float t = clock;
            // Endpoint Hermite ramps meet the source clock with unit slope.
            float start = Mathf.Min(.5f, easeIn / duration);
            float end = Mathf.Min(.5f, easeOut / duration);
            if (t < start) t = Ramp(t, start);
            else if (t > 1 - end) t = 1 - Ramp(1 - t, end);
            Apply(clock * samples[last].time, t * samples[last].time);
            if (elapsed >= duration)
            {
                Playing = false;
                FaceOpponent();
            }
        }

        static float Ramp(float t, float width)
        {
            float x = t / width;
            return t * x * (2 - x);
        }

        void Apply(float time, float motionTime)
        {
            while (index < last && samples[index + 1].time <= time) index++;
            // Extra easing affects transforms only. Keep the exported sprite timestamps.
            int k = index;
            while (k > 0 && samples[k].time > motionTime) k--;
            while (k < last && samples[k + 1].time <= motionTime) k++;
            var a = samples[k];
            var b = samples[Mathf.Min(k + 1, last)];
            float u = Mathf.InverseLerp(a.time, b.time, motionTime);
            float ground = Mathf.InverseLerp(samples[0].field, samples[last].field, Mathf.Lerp(a.field, b.field, u));
            float path = Mathf.InverseLerp(samples[0].orbit, samples[last].orbit, Mathf.Lerp(a.orbit, b.orbit, u));
            grass.SetAngle(initialAngle + fieldRotation * ground);

            // Orbit already includes the field. Both paper figures are siblings of GrassPivot.
            float angle = Mathf.Lerp(spawnAngle, arrivalAngle, path) * Mathf.Deg2Rad;
            miniature.transform.localPosition = orbitRadius * new Vector3(Mathf.Cos(angle), 0, -Mathf.Sin(angle));
            var pose = samples[index];
            miniature.sprite = pose.npc;
            miniature.flipX = pose.flip;
            var tint = miniature.color;
            tint.a = revealSeconds > 0 ? Mathf.SmoothStep(0, 1, elapsed / Mathf.Min(revealSeconds, duration)) : 1;
            miniature.color = tint;
            // The player counters the moving ground at a fixed screen position.
            player.flipX = fieldRotation * playerPosition.y > 0;
            player.sprite = Mathf.Approximately(fieldRotation, 0) ? samples[last].hero : pose.hero;
        }

        void FaceOpponent()
        {
            bool opponentOnLeft = orbitRadius * Mathf.Cos(arrivalAngle * Mathf.Deg2Rad) < playerPosition.x;
            player.flipX = opponentOnLeft;
            miniature.flipX = samples[last].flip ^ opponentOnLeft;
        }

        static bool SamePose(Sample a, Sample b) =>
            a.npc == b.npc && a.hero == b.hero && a.flip == b.flip && a.orbit == b.orbit && a.field == b.field;

        static Sample[] ReadSamples(Cast source)
        {
            var players = new Dictionary<string, Sprite>();
            var npcs = new Dictionary<string, Sprite>();
            foreach (var s in source.playerFrames) players.Add(s.name, s);
            foreach (var s in source.npcFrames) npcs.Add(s.name, s);
            var lines = source.fieldTiming.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var result = new Sample[lines.Length - 1];
            var header = lines[0].Split(',');
            int Column(string name)
            {
                int i = Array.IndexOf(header, name);
                return i >= 0 ? i : throw new FormatException("Missing field timing column: " + name);
            }
            int time = Column("time_s"), field = Column("field_clockwise_deg"), orbit = Column("npc_orbit_deg_from_right");
            int npc = Column("npc_sprite"), flip = Column("npc_flip_x"), hero = Column("player_sprite");
            for (int i = 0; i < result.Length; i++)
            {
                var row = lines[i + 1].Split(',');
                float Number(int c) => float.Parse(row[c], CultureInfo.InvariantCulture);
                result[i] = new Sample {
                    time = Number(time), field = Number(field), orbit = Number(orbit),
                    npc = npcs[row[npc]], flip = row[flip] == "1", hero = players[row[hero]]
                };
                if (i > 0 && result[i].time <= result[i-1].time)
                    throw new FormatException("Field timing keys must be in increasing order.");
            }
            if (result.Length < 2 || result[0].time != 0)
                throw new FormatException("Field timing needs at least two keys starting at zero.");
            return result;
        }
    }
}
