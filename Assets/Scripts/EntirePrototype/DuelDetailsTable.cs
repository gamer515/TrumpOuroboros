using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrumpOuroboros.Prototype
{
    // This overlay is built once on the first F3 press. Each value has its own fixed cell.
    internal sealed class DuelDetailsTable
    {
        private const float Width = 852, Height = 312;
        private static readonly Color32 Text = new Color32(241, 246, 255, 255);
        private static readonly Color32 Muted = new Color32(169, 191, 214, 255);
        private static readonly Color32 Gold = new Color32(255, 217, 127, 255);
        private static readonly Color32 Mint = new Color32(126, 244, 206, 255);
        private static readonly Color32 Peach = new Color32(255, 174, 143, 255);
        private readonly TMP_Text template;
        private readonly RectTransform panel;
        private readonly TMP_Text stage, stock, damage;
        private readonly Side player, npc;

        public DuelDetailsTable(TMP_Text source, string[] statNames)
        {
            template = source;
            panel = (RectTransform)source.transform.parent;
            // Leave the board's header, cards and action buttons accessible.
            panel.anchorMin = new Vector2(.5f - Width / 2048, 1 - (82 + Height) / 576);
            panel.anchorMax = new Vector2(.5f + Width / 2048, 1 - 82f / 576);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color32(14, 26, 43, 255);
            template.gameObject.SetActive(false);

            Fill(0, 0, Width, 34, new Color32(35, 53, 77, 255));
            stage = Cell("Stage", 20, 0, 170, 34, Gold, 26, TextAlignmentOptions.Left);
            stock = Cell("Stock", 226, 0, 400, 34, Text);
            damage = Cell("Damage", 634, 0, 198, 34, Text, 23, TextAlignmentOptions.Right);
            player = new Side(this, 12, "플레이어", Mint, statNames);
            npc = new Side(this, 432, "NPC", Peach, statNames);
        }

        public void Refresh(EndlessRun run, DuelRound round)
        {
            stage.text = $"스테이지 {run.Stage}";
            var pool = round.Coins;
            stock.text = $"남은 코인     공격 {pool.Remaining(StatKind.Attack)}     방어 {pool.Remaining(StatKind.Defense)}";
            var hit = round.LastHit;
            damage.text = hit == null ? "피해   -" : $"피해   {(hit.PlayerAttacks ? "NPC" : "플레이어")}  -{hit.HpLost} HP";

            var p = round.Player;
            var n = round.Npc;
            var cfg = round.Settings;
            var coins = pool.Locked ? p.Coins : pool.Bonus;
            var preview = Stats.Combine(p.Base, coins, p.Cards, p.Multiplier);
            var opponent = n.Final;
            float chance = DuelMath.Initiative(preview.Willpower, opponent.Willpower, cfg.minimumInitiative);
            player.Update(p, cfg, cfg.maxHp, coins, preview, opponent.Attack, chance);
            npc.Update(n, cfg, cfg.npcHp, n.Coins, opponent, preview.Attack, 1 - chance);
        }

        private sealed class Side
        {
            private readonly TMP_Text hp, total, pairs, twoPairs, triples, modifier, initiative, block, special;
            private readonly TMP_Text[,] values = new TMP_Text[4, 5];

            public Side(DuelDetailsTable table, float x, string title, Color32 accent, string[] statNames)
            {
                const int width = 408;
                var tint = accent;
                tint.a = 26;
                table.Fill(x, 42, width, 2, accent);
                table.Fill(x, 44, width, 32, tint);
                table.Cell(title, x + 10, 44, 108, 32, accent, 27, TextAlignmentOptions.Left);
                hp = table.Cell("HP", x + 120, 44, 148, 32, Text, 26);
                total = table.Cell("Total", x + 270, 44, 128, 32, Text, 25, TextAlignmentOptions.Right);

                pairs = table.Cell("Pairs", x, 76, 82, 30, Muted);
                twoPairs = table.Cell("Two pairs", x + 82, 76, 100, 30, Muted);
                triples = table.Cell("Triples", x + 182, 76, 96, 30, Muted);
                modifier = table.Cell("Special bonus", x + 278, 76, 130, 30, Muted);

                const int labelWidth = 78, columnWidth = 66, rowHeight = 31;
                table.Fill(x, 106, width, 27, new Color32(40, 58, 81, 255));
                table.Fill(x, 164, width, rowHeight, new Color32(24, 40, 61, 255));
                table.Fill(x, 226, width, rowHeight, new Color32(24, 40, 61, 255));
                table.Fill(x + width - columnWidth, 106, columnWidth, 151, tint);
                table.Cell("능력치", x, 106, labelWidth, 27, Muted);
                string[] headers = { "기본", "코인", "카드", "배율", "최종" };
                for (int col = 0; col < headers.Length; col++)
                {
                    float left = x + labelWidth + columnWidth * col;
                    var color = col == 4 ? accent : Muted;
                    table.Cell(headers[col], left, 106, columnWidth, 27, color);
                    for (int row = 0; row < statNames.Length; row++)
                    {
                        float top = 133 + rowHeight * row;
                        if (col == 0) table.Cell(statNames[row], x, top, labelWidth, rowHeight, Text, 25);
                        values[row, col] = table.Cell(statNames[row] + headers[col], left, top, columnWidth,
                            rowHeight, col == 0 ? Text : color, col == 4 ? 29 : 25);
                    }
                }

                table.Fill(x, 263, width, 41, new Color32(31, 49, 72, 255));
                initiative = table.Cell("Initiative", x, 263, 136, 41, Text);
                block = table.Cell("Block", x + 136, 263, 118, 41, Text);
                special = table.Cell("Special", x + 254, 263, 154, 41, Text);
            }

            public void Update(Fighter fighter, DuelSettings cfg, int maxHp, Stats coins, Stats final,
                int incomingAttack, float chance)
            {
                hp.text = $"HP  {fighter.Hp} / {maxHp}";
                total.text = fighter.Hand.Count == 0 ? "-" : fighter.NextAce >= 0 ? "A 선택 중" :
                    fighter.Total > 21 ? $"{fighter.Total}점 버스트" : $"{fighter.Total}점";
                total.color = fighter.NextAce >= 0 ? Text : fighter.Total > 21 ? Peach : fighter.Total == 21 ? Gold : Text;
                SetCount(pairs, "페어", fighter.Poker.Pairs);
                SetCount(twoPairs, "투페어", fighter.Poker.TwoPairs);
                SetCount(triples, "트리플", fighter.Poker.Triples);
                modifier.text = $"특수 {fighter.Modifier * 100:+0;-0;0}%p";
                modifier.color = EffectColor(fighter.Modifier);

                for (int i = 0; i < values.GetLength(0); i++)
                {
                    var stat = (StatKind)i;
                    values[i, 0].text = fighter.Base[stat].ToString();
                    SetBonus(values[i, 1], coins[stat]);
                    SetBonus(values[i, 2], fighter.Cards[stat]);
                    float multiplier = stat == StatKind.Magic ? 1 : fighter.Multiplier;
                    values[i, 3].text = stat == StatKind.Magic ? "-" : $"x{multiplier:0.0#}";
                    values[i, 3].color = EffectColor(multiplier - 1);
                    values[i, 4].text = final[stat].ToString();
                }

                initiative.text = $"공격권  {chance * 100:0.0}%";
                block.text = $"방어  {DuelMath.BlockChance(incomingAttack, final.Defense) * 100:0.0}%";
                special.text = $"특수 공격  {DuelMath.SpecialChance(final.Attack, fighter.Modifier, cfg) * 100:0.0}%";
            }

            private static Color32 EffectColor(float amount) => amount > 0 ? Gold : amount < 0 ? Peach : Muted;

            private static void SetBonus(TMP_Text cell, int value)
            {
                cell.text = value.ToString("+0;-0;-");
                cell.color = EffectColor(value);
            }

            private static void SetCount(TMP_Text cell, string name, int count)
            {
                cell.text = $"{name} {count}";
                cell.color = EffectColor(count);
            }
        }

        private TMP_Text Cell(string label, float x, float y, float w, float h, Color32 color,
            float size = 23, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = Object.Instantiate(template, panel);
            Place(text.rectTransform, x, y, w, h);
            text.name = label;
            text.text = label;
            text.color = color;
            text.alignment = alignment;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.gameObject.SetActive(true);
            return text;
        }

        private void Fill(float x, float y, float w, float h, Color32 color)
        {
            var image = new GameObject("Band", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = panel.gameObject.layer;
            image.transform.SetParent(panel, false);
            image.raycastTarget = false;
            image.color = color;
            Place(image.rectTransform, x, y, w, h);
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = new Vector2(x / Width, 1 - (y + h) / Height);
            rect.anchorMax = new Vector2((x + w) / Width, 1 - y / Height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
