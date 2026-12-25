using System.Collections.Generic;

namespace TrumpOuroboros.Prototype
{
    public struct PokerResult
    {
        public Stats Bonus;
        public int Pairs, TwoPairs, Triples;
        public int CardMask;
        public bool Includes(int index) => (CardMask & (1 << index)) != 0;
    }

    public static class PokerRules
    {
        public static PokerResult Evaluate(IReadOnlyList<CardData> hand, DuelSettings settings)
        {
            var result = new PokerResult();
            var pairs = new List<(int rank, int cards, int suits)>();
            for (int i = 0; i < hand.Count; i++)
            for (int j = i + 1; j < hand.Count; j++)
            {
                int rank = hand[i].number;
                if (hand[j].number != rank) continue;
                int cards = (1 << i) | (1 << j);
                int suits = (1 << (int)hand[i].stat) | (1 << (int)hand[j].stat);
                result.Pairs++;
                Apply(ref result, cards, suits, settings.pairBonus);

                // Match only earlier pairs of another rank, so each four-card set scores once.
                foreach (var other in pairs)
                {
                    if (other.rank == rank) continue;
                    result.TwoPairs++;
                    Apply(ref result, cards | other.cards, suits | other.suits, settings.twoPairBonus);
                }
                pairs.Add((rank, cards, suits));

                for (int k = j + 1; k < hand.Count; k++)
                {
                    if (hand[k].number != rank) continue;
                    result.Triples++;
                    Apply(ref result, cards | (1 << k), suits | (1 << (int)hand[k].stat), settings.tripleBonus);
                }
            }
            return result;
        }

        private static void Apply(ref PokerResult result, int cards, int suits, int points)
        {
            result.CardMask |= cards;
            for (int i = 0; i < 4; i++)
                if ((suits & (1 << i)) != 0) result.Bonus[(StatKind)i] += points;
        }
    }
}
