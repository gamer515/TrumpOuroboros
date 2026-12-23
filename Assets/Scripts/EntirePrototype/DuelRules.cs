using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrumpOuroboros.Prototype
{
    // Enum order matches the existing scene's serialized card and badge catalog.
    public enum StatKind { Attack, Defense, Magic, Willpower }
    public enum DuelPhase { Investing, PlayerTurn, Reveal, NpcTurn, Ready, Fighting, Finished }

    [Serializable]
    public sealed class CardData
    {
        public string id;
        public StatKind stat;
        [Range(1, 13)] public int number;
        [Tooltip("임시 강화량. 블랙잭 점수와 독립적입니다."), Range(0, 20)] public int bonus = 1;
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
        [Header("코인 테스트 설정 (매 결투에 지급)")]
        [Min(0)] public int maxBet = 5;
        [Min(0)] public int attackCoins = 5, defenseCoins = 5;
        [Range(1, 20)] public int attackPerCoin = 1, defensePerCoin = 1;
        [Header("블랙잭 테스트 설정")]
        [Range(1, 21)] public int npcStandAt = 17;
        public bool keepBonusOnBust;
        [Range(0, 1)] public float twentyOneBonus = .1f, bustPenalty = .1f;
        [Header("결투 테스트 설정")]
        [Min(1)] public int maxHp = 50;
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

        public static Stats Roll(System.Random random) => new Stats
        {
            Attack = random.Next(1, 11), Defense = random.Next(1, 11),
            Magic = random.Next(1, 11), Willpower = random.Next(1, 11)
        };

        public static Stats Combine(Stats basis, Stats coins, Stats cards)
        {
            var result = new Stats();
            for (int i = 0; i < 4; i++)
            {
                var stat = (StatKind)i;
                result[stat] = Mathf.Clamp(basis[stat] + coins[stat] + cards[stat], 1, 20);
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

        public static float Modifier(int total, DuelSettings settings) =>
            total == 21 ? settings.twentyOneBonus : total > 21 ? -settings.bustPenalty : 0;

        public static Stats Bonuses(IReadOnlyList<CardData> cards, bool keepBonusOnBust)
        {
            var bonus = new Stats();
            if (Total(cards) <= 21 || keepBonusOnBust)
                foreach (var card in cards) bonus[card.stat] += card.bonus;
            return bonus;
        }
    }

    public sealed class Fighter
    {
        private readonly List<CardData> hand = new List<CardData>();
        public IReadOnlyList<CardData> Hand => hand;
        public int Total => Blackjack.Total(hand);
        public Stats Base { get; }
        public Stats Coins { get; private set; }
        public Stats Cards { get; private set; }
        public Stats Final => Stats.Combine(Base, Coins, Cards);
        public float Modifier { get; private set; }
        public int Hp { get; private set; }

        internal Fighter(System.Random random) => Base = Stats.Roll(random);
        internal void Receive(CardData card) => hand.Add(card);
        internal void Invest(Stats bonus) => Coins = bonus;

        internal void ResolveHand(DuelSettings settings)
        {
            Cards = Blackjack.Bonuses(hand, settings.keepBonusOnBust);
            Modifier = Blackjack.Modifier(Total, settings);
        }

        internal void BeginFight(int hp) => Hp = hp;
        internal void TakeDamage(int damage) => Hp = Math.Max(0, Hp - damage);

        internal void ClearBoosts()
        {
            Coins = Cards = default;
            Modifier = 0;
        }
    }

    public sealed class CoinSelection
    {
        private readonly DuelSettings settings;
        public int Attack { get; private set; }
        public int Defense { get; private set; }
        public int Total => Attack + Defense;
        public bool Locked { get; private set; }
        public int Count(StatKind stat) => stat == StatKind.Attack ? Attack : stat == StatKind.Defense ? Defense : 0;
        public int Stock(StatKind stat) => stat == StatKind.Attack ? settings.attackCoins :
            stat == StatKind.Defense ? settings.defenseCoins : 0;
        public int Remaining(StatKind stat) => Stock(stat) - Count(stat);

        public Stats Bonus => new Stats
        {
            Attack = Attack * settings.attackPerCoin, Defense = Defense * settings.defensePerCoin
        };

        internal CoinSelection(DuelSettings settings) => this.settings = settings;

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
        public static float Initiative(int playerWill, int npcWill, float playerModifier, float npcModifier, float limit)
            => Mathf.Clamp((float)playerWill / (playerWill + npcWill) + playerModifier - npcModifier, limit, 1f - limit);

        public static float BlockChance(int attack, int defense) => (float)defense / (attack + defense);
        public static int Damage(int attack, bool blocked, float reduction) =>
            blocked ? Mathf.Max(1, Mathf.CeilToInt(attack * (1f - reduction))) : attack;
    }

    // Each exchange is also its own identity, so a late impact cannot affect another attack.
    public sealed class Exchange
    {
        public readonly bool PlayerAttacks, Blocked;
        public readonly float PlayerChance, BlockChance;
        public readonly int Damage;
        public bool Applied { get; internal set; }

        internal Exchange(Fighter player, Fighter npc, DuelSettings settings, System.Random random)
        {
            PlayerChance = DuelMath.Initiative(player.Final.Willpower, npc.Final.Willpower,
                player.Modifier, npc.Modifier, settings.minimumInitiative);
            PlayerAttacks = random.NextDouble() < PlayerChance;
            int attack = (PlayerAttacks ? player : npc).Final.Attack;
            int defense = (PlayerAttacks ? npc : player).Final.Defense;
            BlockChance = DuelMath.BlockChance(attack, defense);
            Blocked = random.NextDouble() < BlockChance;
            Damage = DuelMath.Damage(attack, Blocked, settings.blockReduction);
        }
    }

    public sealed class DuelRound
    {
        private readonly System.Random random;
        private readonly List<CardData> deck;
        public DuelSettings Settings { get; }
        public Fighter Player { get; }
        public Fighter Npc { get; }
        public CoinSelection Coins { get; }
        public DuelPhase Phase { get; private set; } = DuelPhase.Investing;
        public bool Hidden => Phase == DuelPhase.PlayerTurn || Phase == DuelPhase.Reveal;
        public Exchange Current { get; private set; }
        public int ExchangeCount { get; private set; }

        public DuelRound(DuelSettings settings, IEnumerable<CardData> catalog, System.Random random)
        {
            Settings = settings.Snapshot();
            this.random = random;
            deck = new List<CardData>(catalog);
            var ids = new HashSet<string>();
            foreach (var card in deck)
                if (card == null || string.IsNullOrEmpty(card.id) || !ids.Add(card.id) ||
                    card.number < 1 || card.number > 13 || (uint)card.stat > 3 || card.bonus < 0)
                    throw new ArgumentException("Invalid or duplicate card.", nameof(catalog));
            if (deck.Count < 4) throw new ArgumentException("At least four cards required.", nameof(catalog));
            Player = new Fighter(random);
            Npc = new Fighter(random);
            Coins = new CoinSelection(Settings);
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
            Player.Invest(Coins.Bonus);
            Deal(Player);
            Deal(Npc);
            Deal(Player);
            Deal(Npc);
            Phase = DuelPhase.PlayerTurn;
            if (Player.Total >= 21 || deck.Count == 0) Stand();
            return true;
        }

        public bool Hit()
        {
            if (Phase != DuelPhase.PlayerTurn) return false;
            Deal(Player);
            if (Player.Total >= 21 || deck.Count == 0) Stand();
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
            Player.BeginFight(Settings.maxHp);
            Npc.BeginFight(Settings.maxHp);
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
            (attack.PlayerAttacks ? Npc : Player).TakeDamage(attack.Damage);
            attack.Applied = true;
            return true;
        }

        public bool Complete(Exchange attack)
        {
            if (attack == null || Current != attack || !attack.Applied) return false;
            Current = null;
            if (Player.Hp == 0 || Npc.Hp == 0)
            {
                Phase = DuelPhase.Finished;
                Player.ClearBoosts();
                Npc.ClearBoosts();
            }
            return true;
        }
    }
}
