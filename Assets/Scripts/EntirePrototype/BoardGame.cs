using System.Collections;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    [RequireComponent(typeof(BoardUI))]
    public sealed class BoardGame : MonoBehaviour
    {
        [SerializeField] private MeadowEntrance entrance;
        [SerializeField] private Sprite[] whirlwindFrames;
        [SerializeField, Range(9, 24)] private int impactFrame = 16;
        [SerializeField, Tooltip("새 결투에서 적용됩니다.")] private DuelSettings settings = new DuelSettings();
        [SerializeField] private CardData[] cardCatalog;
        [SerializeField] private BadgeArt[] badgeArt;
        [SerializeField] private Sprite cardBack;
        [SerializeField, Min(.05f)] private float revealDelay = .65f;
        [SerializeField, Min(.1f)] private float motionSpeed = 1f;

        private readonly System.Random random = new System.Random();
        private DuelMotion motion;
        private BoardUI view;
        public DuelRound Round { get; private set; }
        public Sprite CardBack => cardBack;

        private void Start()
        {
            view = GetComponent<BoardUI>();
            view.Bind(this);
            StartCoroutine(Enter());
        }

        public Sprite GetBadge(StatKind stat, int tier)
        {
            foreach (var art in badgeArt)
                if (art.stat == stat && tier >= 1 && tier <= art.tiers.Length) return art.tiers[tier - 1];
            return null;
        }

        private IEnumerator Enter()
        {
            Round = null;
            motion?.Restore();
            view.Refresh();
            entrance.Spawn();
            while (entrance.Playing) yield return null;
            motion = new DuelMotion(entrance, motionSpeed, whirlwindFrames, impactFrame);
            Round = new DuelRound(settings, cardCatalog, random);
            view.Refresh();
        }

        public void ChangeCoin(StatKind stat, int delta)
        {
            if (Round != null && Round.ChangeCoin(stat, delta)) view.Refresh();
        }

        public void Confirm() => AfterInput(Round != null && Round.Confirm());
        public void Hit() => AfterInput(Round != null && Round.Hit());
        public void Stand() => AfterInput(Round != null && Round.Stand());

        public void NextDuel()
        {
            if (Round?.Phase == DuelPhase.Finished) StartCoroutine(Enter());
        }

        private void AfterInput(bool accepted)
        {
            if (!accepted) return;
            view.Refresh();
            if (Round.Phase == DuelPhase.Reveal) StartCoroutine(Resolve());
        }

        private IEnumerator Resolve()
        {
            var delay = new WaitForSeconds(revealDelay);
            while (Round.Phase == DuelPhase.Reveal || Round.Phase == DuelPhase.NpcTurn)
            {
                yield return delay;
                Round.AdvanceNpc();
                view.Refresh();
            }
            yield return delay;
            if (!Round.BeginDuel()) yield break;
            view.Refresh();
            yield return motion.Approach();

            while (Round.Phase == DuelPhase.Fighting)
            {
                var exchange = Round.Prepare();
                view.Refresh();
                yield return motion.Strike(exchange.PlayerAttacks);
                if (!Round.Impact(exchange)) yield break;
                view.Refresh();
                bool lethal = Round.Player.Hp == 0 || Round.Npc.Hp == 0;
                yield return motion.React(exchange, lethal);
                Round.Complete(exchange);
            }
            view.Refresh();
        }
    }
}
