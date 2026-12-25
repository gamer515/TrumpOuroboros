using System.Collections;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    [RequireComponent(typeof(BoardUI))]
    public sealed class BoardGame : MonoBehaviour
    {
        [SerializeField] private MeadowEntrance entrance;
        [SerializeField] private DuelClip punch, groundSlam, whirlwind, transformation, npcAttack;
        [SerializeField] private JackpotArt jackpot;
        [SerializeField, Tooltip("새 게임에서 적용됩니다.")] private DuelSettings settings = new DuelSettings();
        [SerializeField] private CardData[] cardCatalog;
        [SerializeField] private BadgeArt[] badgeArt;
        [SerializeField] private Sprite cardBack;
        [SerializeField, Min(.05f)] private float revealDelay = .65f;
        [SerializeField, Min(.1f)] private float motionSpeed = 1f;

        private readonly System.Random random = new System.Random();
        private DuelMotion motion;
        private BoardUI view;
        private bool nextWhirlwind;
        public bool UsingWhirlwind { get; private set; }
        public EndlessRun Run { get; private set; }
        public DuelRound Round { get; private set; }
        public Sprite CardBack => cardBack;

        private void Start()
        {
            view = GetComponent<BoardUI>();
            view.Bind(this);
            Run = new EndlessRun(settings, cardCatalog, random);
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
            motion = new DuelMotion(entrance, motionSpeed, punch, groundSlam, whirlwind, transformation, npcAttack, jackpot);
            Round = Run.BeginStage();
            view.Refresh();
        }

        public void ChangeCoin(StatKind stat, int delta)
        {
            if (Round != null && Round.ChangeCoin(stat, delta)) view.Refresh();
        }

        public void Confirm() => AfterInput(Round != null && Round.Confirm());
        public void Hit() => AfterInput(Round != null && Round.Hit());
        public void Stand() => AfterInput(Round != null && Round.Stand());

        public void ChooseAce(int value) => AfterInput(Round != null && Round.ChooseAce(value));

        public void ChooseReward(StatKind stat)
        {
            if (Run.ChooseReward(stat)) StartCoroutine(Enter());
        }

        public void Restart()
        {
            if (Round?.Phase != DuelPhase.Finished || !Run.GameOver) return;
            nextWhirlwind = false;
            Run = new EndlessRun(settings, cardCatalog, random);
            StartCoroutine(Enter());
        }

        private void AfterInput(bool accepted)
        {
            if (!accepted) return;
            view.Refresh();
            if (Round.Phase == DuelPhase.Reveal) StartCoroutine(Resolve());
        }

        private IEnumerator Resolve()
        {
            if (Round.Player.Total == 21) yield return motion.TransformPlayer();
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
                UsingWhirlwind = exchange.PlayerAttacks && exchange.Special && nextWhirlwind;
                if (exchange.PlayerAttacks && exchange.Special) nextWhirlwind = !nextWhirlwind;
                view.Refresh();
                yield return motion.Strike(exchange, UsingWhirlwind);
                if (!Round.Impact(exchange)) yield break;
                view.Refresh();
                bool lethal = Round.Player.Hp == 0 || Round.Npc.Hp == 0;
                yield return motion.React(exchange, lethal);
                Round.Complete(exchange);
            }
            motion.EndJackpot();
            view.Refresh();
        }
    }
}
