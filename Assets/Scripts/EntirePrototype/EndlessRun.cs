using System.Collections.Generic;

namespace TrumpOuroboros.Prototype
{
    /// <summary>Owns only the resources that survive a duel. A new instance starts a new run.</summary>
    public sealed class EndlessRun
    {
        private readonly System.Random random;
        private readonly DuelSettings settings;
        private readonly List<CardData> deck;
        public Stats Base { get; }
        public int Hp { get; private set; }
        public int AttackCoins { get; private set; }
        public int DefenseCoins { get; private set; }
        public int Stage { get; private set; } = 1;
        public DuelRound Current { get; private set; }
        public bool GameOver => Hp == 0;

        public EndlessRun(DuelSettings config, IEnumerable<CardData> catalog, System.Random random)
        {
            this.random = random;
            settings = config.Snapshot();
            deck = new List<CardData>(catalog);
            Base = Stats.Roll(random, 5, 10);
            Hp = settings.maxHp;
            AttackCoins = settings.attackCoins;
            DefenseCoins = settings.defenseCoins;
        }

        public DuelRound BeginStage()
        {
            if (GameOver || Current != null) return null;
            Current = new DuelRound(this, settings, deck, random);
            return Current;
        }

        internal void Pay(CoinSelection coins)
        {
            AttackCoins -= coins.Attack;
            DefenseCoins -= coins.Defense;
        }

        internal void UpdateHp(int hp) => Hp = hp;

        public bool ChooseReward(StatKind stat)
        {
            if (GameOver || Current?.Phase != DuelPhase.Finished) return false;
            if (stat == StatKind.Attack) AttackCoins += settings.rewardCoins;
            else if (stat == StatKind.Defense) DefenseCoins += settings.rewardCoins;
            else return false;
            Current = null;
            Stage++;
            return true;
        }
    }
}
