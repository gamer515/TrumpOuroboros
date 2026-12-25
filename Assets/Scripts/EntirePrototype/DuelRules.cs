using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    // Enum order matches the existing scene's serialized card and badge catalog.
    public enum StatKind { Attack, Defense, Magic, Willpower }
    public enum DuelPhase { Investing, ChooseAce, PlayerTurn, Reveal, NpcTurn, Ready, Fighting, Finished }

    [Serializable]
    public sealed class CardData
    {
        public string id;
        public StatKind stat;
        [Range(1, 13)] public int number;
        public Sprite front;
    }

    [Serializable]
    public sealed class BadgeArt
    {
        public StatKind stat;
        public Sprite[] tiers;
    }

    [Serializable]
    public sealed class DuelSettings
    {
        [Header("무한 모드 (시작 시 지급)")]
        [Min(0)] public int maxBet = 5;
        [Min(0)] public int attackCoins = 3, defenseCoins = 3;
        [Min(1)] public int rewardCoins = 2;
        [Range(1, 20)] public int attackPerCoin = 1, defensePerCoin = 1;
        [Header("블랙잭 테스트 설정")]
        [Range(1, 21)] public int npcStandAt = 17;
        [Min(0)] public int pairBonus = 2, twoPairBonus = 4, tripleBonus = 5;
        [Min(0)] public float twentyOneMultiplier = 1.2f, bustMultiplier = .8f;
        [Range(0, 1)] public float specialBonus = .1f, specialPenalty = .1f;
        [Header("결투 테스트 설정")]
        [Min(1)] public int maxHp = 50, npcHp = 50;
        [Min(1)] public int specialThreshold = 10, specialStep = 5;
        [Range(0, 1)] public float chancePerStep = .1f, maxSpecialChance = .5f;
        [Min(1)] public float specialDamage = 1.5f;
        [Range(0, .5f)] public float minimumInitiative = .25f;
        [Range(0, 1)] public float blockReduction = .5f;

        public DuelSettings Snapshot() => (DuelSettings)MemberwiseClone();
    }

    public struct Stats
    {
        public int Attack, Defense, Magic, Willpower;

        public int this[StatKind stat]
        {
            get => stat switch
            {
                StatKind.Attack => Attack, StatKind.Defense => Defense,
                StatKind.Magic => Magic, StatKind.Willpower => Willpower,
                _ => throw new ArgumentOutOfRangeException(nameof(stat))
            };
            set
            {
                switch (stat)
                {
                    case StatKind.Attack: Attack = value; break;
                    case StatKind.Defense: Defense = value; break;
                    case StatKind.Magic: Magic = value; break;
                    case StatKind.Willpower: Willpower = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(stat));
                }
            }
        }

        public static Stats Roll(System.Random random, int minimum, int maximum) => new Stats
        {
            Attack = random.Next(minimum, maximum + 1), Defense = random.Next(minimum, maximum + 1),
            Magic = random.Next(minimum, maximum + 1), Willpower = random.Next(minimum, maximum + 1)
        };

        public static Stats Combine(Stats basis, Stats coins, Stats cards, float multiplier = 1f)
        {
            var result = new Stats();
            for (int i = 0; i < 4; i++)
            {
                var stat = (StatKind)i;
                int sum = basis[stat] + coins[stat] + cards[stat];
                result[stat] = Math.Max(1, stat == StatKind.Magic ? sum : Mathf.FloorToInt(sum * multiplier));
            }
            return result;
        }

        public static int BadgeTier(int value) => Mathf.Clamp((value + 4) / 5, 1, 5);
    }

    public static class Blackjack
    {
        public static int Total(IReadOnlyList<CardData> cards)
        {
            int sum = 0;
            bool ace = false;
            foreach (var card in cards)
            {
                sum += Math.Min(card.number, 10);
                ace |= card.number == 1;
            }
            return ace && sum <= 11 ? sum + 10 : sum;
        }

        public static bool NpcHits(int total, DuelSettings settings) =>
            total < 21 && total < settings.npcStandAt;

        public static float SpecialModifier(int total, DuelSettings settings) =>
            total == 21 ? settings.specialBonus : total > 21 ? -settings.specialPenalty : 0;

        public static float Multiplier(int total, DuelSettings settings) =>
            total == 21 ? settings.twentyOneMultiplier : total > 21 ? settings.bustMultiplier : 1f;
    }

    public sealed class Fighter
    {
        private readonly List<CardData> hand = new List<CardData>();
        private readonly bool manualAces;
        public IReadOnlyList<CardData> Hand => hand;
        public int Total { get; private set; }
        public int NextAce { get; private set; } = -1;
        public int HighAces { get; private set; }
        public bool HighAceAt(int index) => (HighAces & (1 << index)) != 0;
        public Stats Base { get; }
        public Stats Coins { get; private set; }
        public PokerResult Poker { get; private set; }
        public Stats Cards => Poker.Bonus;
        public Stats Final => Stats.Combine(Base, Coins, Cards, Multiplier);
        public float Multiplier { get; private set; } = 1f;
        public float Modifier { get; private set; }
        public int Hp { get; private set; }

        internal Fighter(Stats stats, int hp, bool manualAces = false)
        {
            Base = stats;
            Hp = hp;
            this.manualAces = manualAces;
        }

        internal void Receive(CardData card)
        {
            hand.Add(card);
            if (!manualAces)
            {
                Total = Blackjack.Total(hand);
                return;
            }
            // Player choices are local to the hand and never change the shared card asset.
            HighAces = 0;
            NextAce = hand.FindIndex(c => c.number == 1);
            Total = 0;
            foreach (var item in hand) Total += Math.Min(10, item.number);
        }

        internal bool ChooseAce(int value)
        {
            if (NextAce < 0 || (value != 1 && value != 11)) return false;
            if (value == 11)
            {
                HighAces |= 1 << NextAce;
                Total += 10;
            }
            NextAce = hand.FindIndex(NextAce + 1, c => c.number == 1);
            return true;
        }

        internal void Invest(Stats bonus) => Coins = bonus;
        internal void UpdatePoker(DuelSettings settings) =>
            Poker = Total > 21 || NextAce >= 0 ? default : PokerRules.Evaluate(hand, settings);

        internal void ResolveHand(DuelSettings settings)
        {
            Multiplier = Blackjack.Multiplier(Total, settings);
            Modifier = Blackjack.SpecialModifier(Total, settings);
        }

        internal void TakeDamage(int damage) => Hp = Math.Max(0, Hp - damage);
    }

    public sealed class CoinSelection
    {
        private readonly int attackStock, defenseStock;
        private readonly DuelSettings settings;
        public int Attack { get; private set; }
        public int Defense { get; private set; }
        public int Total => Attack + Defense;
        public bool Locked { get; private set; }
        public int Count(StatKind stat) => stat == StatKind.Attack ? Attack : stat == StatKind.Defense ? Defense : 0;
        public int Stock(StatKind stat) => stat == StatKind.Attack ? attackStock :
            stat == StatKind.Defense ? defenseStock : 0;
        public int Remaining(StatKind stat) => Stock(stat) - Count(stat);

        public Stats Bonus => new Stats
        {
            Attack = Attack * settings.attackPerCoin, Defense = Defense * settings.defensePerCoin
        };

        internal CoinSelection(DuelSettings settings, EndlessRun run)
        {
            this.settings = settings;
            attackStock = run.AttackCoins;
            defenseStock = run.DefenseCoins;
        }

        public bool CanChange(StatKind stat, int delta)
        {
            if (Locked || (stat != StatKind.Attack && stat != StatKind.Defense)) return false;
            return delta == 1 ? Total < settings.maxBet && Remaining(stat) > 0 :
                delta == -1 && Count(stat) > 0;
        }

        internal bool Change(StatKind stat, int delta)
        {
            if (!CanChange(stat, delta)) return false;
            if (stat == StatKind.Attack) Attack += delta;
            else Defense += delta;
            return true;
        }

        internal void Lock() => Locked = true;
    }

    public static class DuelMath
    {
        public static float Initiative(int playerWill, int npcWill, float limit) =>
            Mathf.Clamp((float)playerWill / (playerWill + npcWill), limit, 1f - limit);

        public static float BlockChance(int attack, int defense) => (float)defense / (attack + defense);

        public static float SpecialChance(int attack, float adjustment, DuelSettings settings)
        {
            if (attack < settings.specialThreshold) return 0;
            int step = Math.Min(4, 1 + (attack - settings.specialThreshold) / settings.specialStep);
            return Mathf.Clamp(step * settings.chancePerStep + adjustment, 0, settings.maxSpecialChance);
        }

        public static int Damage(int attack, bool special, bool blocked, DuelSettings settings)
        {
            int raw = special ? Mathf.CeilToInt(attack * settings.specialDamage) : attack;
            return blocked ? Mathf.Max(1, Mathf.CeilToInt(raw * (1 - settings.blockReduction))) : raw;
        }
    }

    // Keep the exact rolls until impact. A stale exchange can never apply damage twice.
    public sealed class Exchange
    {
        public readonly bool PlayerAttacks, Special, Blocked;
        public readonly float PlayerChance, SpecialChance, BlockChance;
        public readonly int Damage;
        public bool Applied { get; internal set; }
        public int HpLost { get; internal set; }

        internal Exchange(Fighter player, Fighter npc, DuelSettings settings, System.Random random)
        {
            PlayerChance = DuelMath.Initiative(player.Final.Willpower, npc.Final.Willpower, settings.minimumInitiative);
            PlayerAttacks = random.NextDouble() < PlayerChance;
            var attacker = PlayerAttacks ? player : npc;
            int attack = attacker.Final.Attack;
            int defense = (PlayerAttacks ? npc : player).Final.Defense;
            SpecialChance = DuelMath.SpecialChance(attack, attacker.Modifier, settings);
            Special = random.NextDouble() < SpecialChance;
            BlockChance = DuelMath.BlockChance(attack, defense);
            Blocked = random.NextDouble() < BlockChance;
            Damage = DuelMath.Damage(attack, Special, Blocked, settings);
        }
    }

    public sealed class DuelRound
    {
        private readonly EndlessRun run;
        private readonly System.Random random;
        private readonly List<CardData> deck;
        public DuelSettings Settings { get; }
        public Fighter Player { get; }
        public Fighter Npc { get; }
        public CoinSelection Coins { get; }
        public DuelPhase Phase { get; private set; } = DuelPhase.Investing;
        public bool Hidden => Phase == DuelPhase.ChooseAce || Phase == DuelPhase.PlayerTurn || Phase == DuelPhase.Reveal;
        public Exchange Current { get; private set; }
        public Exchange LastHit { get; private set; }
        public int ExchangeCount { get; private set; }

        internal DuelRound(EndlessRun run, DuelSettings settings, IEnumerable<CardData> catalog, System.Random random)
        {
            this.run = run;
            Settings = settings.Snapshot();
            this.random = random;
            deck = new List<CardData>(catalog);
            var ids = new HashSet<string>();
            foreach (var card in deck)
                if (card == null || string.IsNullOrEmpty(card.id) || !ids.Add(card.id) ||
                    card.number < 1 || card.number > 13 || (uint)card.stat > 3 || card.stat == StatKind.Magic)
                    throw new ArgumentException("Invalid or duplicate card.", nameof(catalog));
            if (deck.Count < 4) throw new ArgumentException("At least four cards required.", nameof(catalog));
            Player = new Fighter(run.Base, run.Hp, true);
            Npc = new Fighter(Stats.Roll(random, 5, 10), Settings.npcHp);
            Coins = new CoinSelection(Settings, run);
        }

        private void Deal(Fighter target)
        {
            int index = random.Next(deck.Count);
            target.Receive(deck[index]);
            deck.RemoveAt(index);
        }

        public bool ChangeCoin(StatKind stat, int delta) => Phase == DuelPhase.Investing && Coins.Change(stat, delta);

        public bool Confirm()
        {
            if (Phase != DuelPhase.Investing) return false;
            Coins.Lock();
            run.Pay(Coins);
            Player.Invest(Coins.Bonus);
            Deal(Player);
            Deal(Npc);
            Deal(Player);
            Deal(Npc);
            CheckHand();
            return true;
        }

        public bool Hit()
        {
            if (Phase != DuelPhase.PlayerTurn) return false;
            Deal(Player);
            CheckHand();
            return true;
        }

        private void CheckHand()
        {
            Player.UpdatePoker(Settings);
            Phase = Player.NextAce >= 0 ? DuelPhase.ChooseAce : DuelPhase.PlayerTurn;
            if (Phase == DuelPhase.PlayerTurn && (Player.Total >= 21 || deck.Count == 0)) Stand();
        }

        public bool ChooseAce(int value)
        {
            if (Phase != DuelPhase.ChooseAce || !Player.ChooseAce(value)) return false;
            CheckHand();
            return true;
        }

        public bool Stand()
        {
            if (Phase != DuelPhase.PlayerTurn) return false;
            Player.ResolveHand(Settings);
            Phase = DuelPhase.Reveal;
            return true;
        }

        public bool AdvanceNpc()
        {
            if (Phase == DuelPhase.Reveal) Phase = DuelPhase.NpcTurn;
            else if (Phase == DuelPhase.NpcTurn && deck.Count > 0 && Blackjack.NpcHits(Npc.Total, Settings)) Deal(Npc);
            else return false;
            Npc.UpdatePoker(Settings);
            if (deck.Count == 0 || !Blackjack.NpcHits(Npc.Total, Settings))
            {
                Npc.ResolveHand(Settings);
                Phase = DuelPhase.Ready;
            }
            return true;
        }

        public bool BeginDuel()
        {
            if (Phase != DuelPhase.Ready) return false;
            Phase = DuelPhase.Fighting;
            return true;
        }

        public Exchange Prepare()
        {
            if (Phase != DuelPhase.Fighting || Current != null) return null;
            Current = new Exchange(Player, Npc, Settings, random);
            ExchangeCount++;
            return Current;
        }

        public bool Impact(Exchange attack)
        {
            if (attack == null || Current != attack || attack.Applied) return false;
            var target = attack.PlayerAttacks ? Npc : Player;
            attack.HpLost = Math.Min(target.Hp, attack.Damage);
            target.TakeDamage(attack.HpLost);
            run.UpdateHp(Player.Hp);
            attack.Applied = true;
            LastHit = attack;
            return true;
        }

        public bool Complete(Exchange attack)
        {
            if (attack == null || Current != attack || !attack.Applied) return false;
            Current = null;
            // Keep results visible until reward selection. Only run resources carry over.
            if (Player.Hp == 0 || Npc.Hp == 0) Phase = DuelPhase.Finished;
            return true;
        }
    }
}
