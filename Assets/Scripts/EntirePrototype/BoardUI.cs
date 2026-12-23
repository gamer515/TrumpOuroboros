using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace TrumpOuroboros.Prototype
{
    public sealed class BoardUI : MonoBehaviour
    {
        private static readonly string[] StatNames = { "공격", "방어", "마력", "의지" };
        [SerializeField] private Button[] npcCards;
        [SerializeField] private Button[] badges;
        [SerializeField] private Button[] coins;
        [SerializeField] private RectTransform hand;
        [SerializeField] private Button[] subtract;
        [SerializeField] private Button bet, stand;
        [SerializeField] private TMP_Text playerInfo, npcInfo, status, investment;
        [SerializeField] private RectTransform playerHealth, npcHealth;

        private readonly List<Button> playerSlots = new List<Button>();
        private readonly List<Button> npcSlots = new List<Button>();
        private BoardGame controller;
        private float nextPrimaryTime;

        public void Bind(BoardGame owner)
        {
            controller = owner;
            foreach (Transform child in hand) playerSlots.Add(child.GetComponent<Button>());
            npcSlots.AddRange(npcCards);
            for (int i = 0; i < subtract.Length; i++)
            {
                var stat = (StatKind)i;
                coins[i].onClick.AddListener(() => owner.ChangeCoin(stat, 1));
                subtract[i].onClick.AddListener(() => owner.ChangeCoin(stat, -1));
            }
            bet.onClick.AddListener(PrimaryAction);
            stand.onClick.AddListener(owner.Stand);
        }

        private void PrimaryAction()
        {
            // The confirm button becomes Hit. Don't turn a double-click into a draw.
            if (Time.unscaledTime < nextPrimaryTime) return;
            nextPrimaryTime = Time.unscaledTime + .2f;
            switch (controller.Round?.Phase)
            {
                case DuelPhase.Investing: controller.Confirm(); break;
                case DuelPhase.PlayerTurn: controller.Hit(); break;
                case DuelPhase.Finished: controller.NextDuel(); break;
            }
        }

        public void Refresh()
        {
            var round = controller.Round;
            var phase = round?.Phase;
            bool investing = phase == DuelPhase.Investing;
            bool choosing = phase == DuelPhase.PlayerTurn;
            bool fighting = phase == DuelPhase.Fighting || phase == DuelPhase.Finished;

            for (int i = 0; i < coins.Length; i++)
            {
                var stat = (StatKind)i;
                var coin = coins[i];
                coin.gameObject.SetActive(round != null);
                coin.interactable = investing && round.Coins.CanChange(stat, 1);
                bool showCount = i < 2 && round != null;
                string label = showCount ? $"{StatNames[i]}  {round.Coins.Count(stat)}" : StatNames[i];
                coin.GetComponentInChildren<TMP_Text>(true).text = coin.interactable ? label + "  +" : label;
                if (i < subtract.Length)
                {
                    subtract[i].gameObject.SetActive(investing);
                    subtract[i].interactable = investing && round.Coins.CanChange(stat, -1);
                }

                var badge = badges[i];
                badge.gameObject.SetActive(round != null && !fighting);
                if (!badge.gameObject.activeSelf) continue;
                int tier = Stats.BadgeTier(round.Npc.Base[stat]);
                badge.image.sprite = controller.GetBadge(stat, tier);
                badge.GetComponentInChildren<TMP_Text>().text = $"{StatNames[i]} {tier}단계";
            }

            ShowHand(playerSlots, round?.Player.Hand, false, false);
            ShowHand(npcSlots, round?.Npc.Hand, true, round?.Hidden == true);
            stand.gameObject.SetActive(choosing);
            bet.gameObject.SetActive(round != null);
            bet.interactable = investing || choosing || phase == DuelPhase.Finished;
            MoveAction((RectTransform)bet.transform, choosing ? .406f : .5f);
            SetPanel(playerInfo, round != null);
            SetPanel(npcInfo, round != null);
            SetPanel(investment, investing);
            SetPanel(status, true);
            playerHealth.gameObject.SetActive(fighting);
            npcHealth.gameObject.SetActive(fighting);
            if (round == null)
            {
                status.text = "NPC 입장 중";
                return;
            }

            if (investing)
            {
                var pool = round.Coins;
                Stats basis = round.Player.Base;
                Stats preview = Stats.Combine(basis, pool.Bonus, default);
                investment.text = $"공격  {basis.Attack}  >  {preview.Attack}       방어  {basis.Defense}  >  {preview.Defense}\n" +
                    $"남은 코인     공격 {pool.Remaining(StatKind.Attack)}     방어 {pool.Remaining(StatKind.Defense)}";
            }

            string playerTotal = HandLabel(round.Player);
            string npcTotal = round.Hidden ? "비공개" : HandLabel(round.Npc);
            playerInfo.text = fighting ? $"플레이어    HP  {round.Player.Hp} / {round.Settings.maxHp}\n{playerTotal}" :
                $"플레이어    {playerTotal}\n{StatLabel(round.Player.Final)}";
            npcInfo.text = fighting ? $"NPC    HP  {round.Npc.Hp} / {round.Settings.maxHp}\n{npcTotal}" :
                investing ? "NPC\n능력치 단계" : $"NPC\n{npcTotal}";
            if (fighting)
            {
                SetHealth(playerHealth, round.Player.Hp, round.Settings.maxHp);
                SetHealth(npcHealth, round.Npc.Hp, round.Settings.maxHp);
            }

            status.text = Status(round);
            bet.GetComponentInChildren<TMP_Text>().text = round.Phase switch
            {
                DuelPhase.Investing => $"코인 베팅   {round.Coins.Total}/{round.Settings.maxBet}",
                DuelPhase.PlayerTurn => "Hit    +1",
                DuelPhase.Reveal => "카드 공개 중",
                DuelPhase.NpcTurn => "NPC 카드 추가",
                DuelPhase.Ready => "결투 준비",
                DuelPhase.Fighting => $"공방   {round.ExchangeCount}",
                _ => "다음 결투"
            };
        }

        private static string StatLabel(Stats stats) =>
            $"공격 {stats.Attack}   방어 {stats.Defense}   마력 {stats.Magic}   의지 {stats.Willpower}";

        private static string HandLabel(Fighter fighter)
        {
            if (fighter.Hand.Count == 0) return "";
            int total = fighter.Total;
            string effect = total > 21 ? " 버스트" : "";
            if (fighter.Modifier != 0) effect += $"  {fighter.Modifier * 100:+0.#;-0.#}%p";
            return $"{total}점{effect}";
        }

        private static string Status(DuelRound round)
        {
            switch (round.Phase)
            {
                case DuelPhase.Investing: return "공격 / 방어 코인 선택";
                case DuelPhase.PlayerTurn: return "카드 추가 또는 멈춤";
                case DuelPhase.Reveal: return "플레이어 카드 확정";
                case DuelPhase.NpcTurn: return "NPC 카드 선택 중";
                case DuelPhase.Ready: return $"결투 준비\n{StatLabel(round.Player.Final)}";
                case DuelPhase.Finished: return round.Player.Hp > 0 ? "플레이어 승리" : "NPC 승리";
            }
            var hit = round.Current;
            if (hit == null) return "결투 시작";
            string attacker = hit.PlayerAttacks ? "플레이어" : "NPC";
            if (!hit.Applied) return hit.PlayerAttacks ? "플레이어 공격\n휠윈드" : "NPC 공격 준비";
            return $"{attacker} 공격\n{(hit.Blocked ? "부분 방어" : "피격")}   -{hit.Damage} HP";
        }

        private static void SetPanel(TMP_Text label, bool active) => label.transform.parent.gameObject.SetActive(active);

        private static void SetHealth(RectTransform bar, int hp, int max)
        {
            bar.anchorMax = new Vector2((float)hp / max, bar.anchorMax.y);
        }

        private static void MoveAction(RectTransform button, float center)
        {
            float half = (button.anchorMax.x - button.anchorMin.x) * .5f;
            button.anchorMin = new Vector2(center - half, button.anchorMin.y);
            button.anchorMax = new Vector2(center + half, button.anchorMax.y);
        }

        private void ShowHand(List<Button> slots, IReadOnlyList<CardData> cards, bool npc, bool hidden)
        {
            int count = cards?.Count ?? 0;
            while (slots.Count < count)
                slots.Add(Instantiate(slots[0], slots[0].transform.parent));

            for (int i = 0; i < slots.Count; i++)
            {
                var button = slots[i];
                button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                if (npc) PlaceNpcCard((RectTransform)button.transform, i, count);
                bool faceDown = hidden && i == 1;
                var card = cards[i];
                button.image.sprite = faceDown ? controller.CardBack : card.front;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.text = faceDown ? "비공개" : $"{StatNames[(int)card.stat]} {card.number}";
                label.enabled = faceDown || button.image.sprite == null;
            }
        }

        // Alternate cards on each side, scaling each row to keep the portrait clear.
        private static void PlaceNpcCard(RectTransform rect, int index, int count)
        {
            int perSide = (count + 1) / 2;
            float width = Mathf.Min(82, 260f / perSide - 6);
            float offset = 166 + index / 2 * (width + 6);
            float center = 512 + (index % 2 == 0 ? -offset : offset);
            rect.anchorMin = new Vector2((center - width * .5f) / 1024, 1 - (179 + width * .75f) / 576);
            rect.anchorMax = new Vector2((center + width * .5f) / 1024, 1 - (179 - width * .75f) / 576);
        }
    }
}
