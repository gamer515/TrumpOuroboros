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

        [SerializeField] private Button toggleDetails;
        [SerializeField] private TMP_Text details;

        private readonly List<Button> playerSlots = new List<Button>();
        private readonly List<Button> npcSlots = new List<Button>();
        private BoardGame controller;
        private float nextActionTime;
        private bool showDetails;
        private DuelDetailsTable detailsTable;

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
            bet.onClick.AddListener(() => Act(false));
            stand.onClick.AddListener(() => Act(true));
            toggleDetails.onClick.AddListener(ToggleDetails);
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.f3Key.wasPressedThisFrame == true) ToggleDetails();
        }

        private void ToggleDetails()
        {
            showDetails = !showDetails;
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            bool visible = showDetails && controller.Round != null;
            SetPanel(details, visible);
            if (!visible) return;
            detailsTable ??= new DuelDetailsTable(details, StatNames);
            detailsTable.Refresh(controller.Run, controller.Round);
        }

        private void Act(bool alternate)
        {
            if (Time.unscaledTime < nextActionTime) return;
            nextActionTime = Time.unscaledTime + .2f;
            switch (controller.Round?.Phase)
            {
                case DuelPhase.Investing: controller.Confirm(); break;
                case DuelPhase.ChooseAce: controller.ChooseAce(alternate ? 11 : 1); break;
                case DuelPhase.PlayerTurn:
                    if (alternate) controller.Stand();
                    else controller.Hit();
                    break;
                case DuelPhase.Finished:
                    if (controller.Run.GameOver) controller.Restart();
                    else controller.ChooseReward(alternate ? StatKind.Defense : StatKind.Attack);
                    break;
            }
        }

        public void Refresh()
        {
            var round = controller.Round;
            var phase = round?.Phase;
            bool investing = phase == DuelPhase.Investing;
            bool rewarding = phase == DuelPhase.Finished && !controller.Run.GameOver;
            bool choosing = phase == DuelPhase.PlayerTurn || phase == DuelPhase.ChooseAce || rewarding;
            bool fighting = phase == DuelPhase.Fighting || phase == DuelPhase.Finished;

            for (int i = 0; i < coins.Length; i++)
            {
                var stat = (StatKind)i;
                var coin = coins[i];
                coin.gameObject.SetActive(round != null);
                coin.interactable = investing && round.Coins.CanChange(stat, 1);
                bool showCount = i < 2 && round != null;
                string label = showCount ? $"{StatNames[i]}  {round.Coins.Remaining(stat)}" : StatNames[i];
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

            ShowHand(playerSlots, round?.Player, false, false);
            ShowHand(npcSlots, round?.Npc, true, round?.Hidden == true);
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
            RefreshDetails();
            if (round == null)
            {
                status.text = $"스테이지 {controller.Run.Stage}   NPC 입장 중";
                return;
            }

            if (investing)
            {
                var pool = round.Coins;
                Stats basis = round.Player.Base;
                Stats preview = Stats.Combine(basis, pool.Bonus, default);
                investment.text = $"공격  {basis.Attack}  >  {preview.Attack}       방어  {basis.Defense}  >  {preview.Defense}\n" +
                    $"투자 코인     공격 {pool.Attack}     방어 {pool.Defense}";
            }

            var settings = round.Settings;
            var player = round.Player;
            var npc = round.Npc;
            string playerLine = investing ? StatLabel(player.Base) : HandLabel(player);
            string npcLine = investing ? "능력치 단계" : round.Hidden ? "비공개" : HandLabel(npc);
            playerInfo.text = $"플레이어    HP {player.Hp}/{settings.maxHp}\n{playerLine}";
            npcInfo.text = $"NPC    HP {npc.Hp}/{settings.npcHp}\n{npcLine}";
            if (fighting)
            {
                SetHealth(playerHealth, player.Hp, settings.maxHp);
                SetHealth(npcHealth, npc.Hp, settings.npcHp);
            }

            status.text = $"스테이지 {controller.Run.Stage}    {Status(round)}";
            bet.GetComponentInChildren<TMP_Text>().text = round.Phase switch
            {
                DuelPhase.Investing => $"코인 베팅   {round.Coins.Total}/{settings.maxBet}",
                DuelPhase.ChooseAce => "A = 1",
                DuelPhase.PlayerTurn => "Hit    +1",
                DuelPhase.Reveal => "카드 공개 중",
                DuelPhase.NpcTurn => "NPC 카드 추가",
                DuelPhase.Ready => "결투 준비",
                DuelPhase.Fighting => $"공방   {round.ExchangeCount}",
                _ => rewarding ? $"공격 코인 +{settings.rewardCoins}" : "다시 시작"
            };
            if (choosing)
                stand.GetComponentInChildren<TMP_Text>().text = rewarding ? $"방어 코인 +{settings.rewardCoins}" :
                    phase == DuelPhase.ChooseAce ? "A = 11" : "Stand";
        }

        private static string StatLabel(Stats stats) =>
            $"공격 {stats.Attack}   방어 {stats.Defense}   마력 {stats.Magic}   의지 {stats.Willpower}";

        private static string HandLabel(Fighter fighter)
        {
            if (fighter.Hand.Count == 0) return "-";
            if (fighter.NextAce >= 0)
            {
                string choices = "";
                for (int i = 0; i < fighter.NextAce; i++)
                    if (fighter.Hand[i].number == 1) choices += fighter.HighAceAt(i) ? "   A=11" : "   A=1";
                return "A 선택 중" + choices;
            }
            if (fighter.Total > 21) return $"{fighter.Total}점  버스트  x{fighter.Multiplier:0.##}";
            var poker = fighter.Poker;
            string label = $"{fighter.Total}점";
            if (fighter.Total == 21) label += $"  x{fighter.Multiplier:0.##}";
            if (poker.Pairs > 0) label += $"  페어 {poker.Pairs}";
            if (poker.TwoPairs > 0) label += $"  투페어 {poker.TwoPairs}";
            if (poker.Triples > 0) label += $"  트리플 {poker.Triples}";
            return label;
        }

        private string Status(DuelRound round)
        {
            switch (round.Phase)
            {
                case DuelPhase.Investing: return "공격 / 방어 코인 선택";
                case DuelPhase.ChooseAce: return $"{round.Player.NextAce + 1}번째 카드 A 선택";
                case DuelPhase.PlayerTurn: return "카드 추가 또는 멈춤";
                case DuelPhase.Reveal: return round.Player.Total == 21 ? "21점 변신" : "플레이어 카드 확정";
                case DuelPhase.NpcTurn: return "NPC 카드 선택 중";
                case DuelPhase.Ready: return $"결투 준비\n{StatLabel(round.Player.Final)}";
                case DuelPhase.Finished: return round.Player.Hp > 0 ? "승리! 보상 선택" : "패배";
            }
            var hit = round.Current;
            if (hit == null) return "결투 시작";
            string attacker = hit.PlayerAttacks ? "플레이어" : "NPC";
            string move = hit.PlayerAttacks ? !hit.Special ? "펀치" : controller.UsingWhirlwind ? "휠윈드" : "지면 강타"
                : hit.Special ? "특수 공격" : "기본 공격";
            return $"{attacker}\n{move}" + (hit.Applied ? $"   {(hit.Blocked ? "부분 방어" : "피격")}  -{hit.HpLost} HP" : "");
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

        private void ShowHand(List<Button> slots, Fighter fighter, bool npc, bool hidden)
        {
            var cards = fighter?.Hand;
            int count = cards?.Count ?? 0;
            while (slots.Count < count)
            {
                var extra = Instantiate(slots[0], slots[0].transform.parent);
                // Keep additional NPC draws in the card layer, behind the diagnostics panel.
                extra.transform.SetSiblingIndex(slots[slots.Count - 1].transform.GetSiblingIndex() + 1);
                slots.Add(extra);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                var button = slots[i];
                button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                bool raised = !hidden && (fighter.Poker.Includes(i) || fighter.NextAce == i);
                var rect = (RectTransform)button.transform;
                if (npc) PlaceNpcCard(rect, i, count, raised);
                else PlacePlayerCard(rect, i, count, raised);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                bool faceDown = hidden && i == 1;
                var card = cards[i];
                button.image.sprite = faceDown ? controller.CardBack : card.front;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.text = faceDown ? "비공개" : $"{StatNames[(int)card.stat]} {card.number}";
                label.enabled = faceDown || button.image.sprite == null;
            }
        }

        private static void PlacePlayerCard(RectTransform rect, int index, int count, bool raised)
        {
            float spacing = Mathf.Min(86, 444f / count);
            float width = Mathf.Min(68, spacing - 6);
            float center = 222 + (index - (count - 1) * .5f) * spacing;
            float y = raised ? 56 : 47;
            rect.anchorMin = new Vector2((center - width * .5f) / 444, (y - width * .75f) / 104);
            rect.anchorMax = new Vector2((center + width * .5f) / 444, (y + width * .75f) / 104);
        }

        // Alternate cards on each side, scaling each row to keep the portrait clear.
        private static void PlaceNpcCard(RectTransform rect, int index, int count, bool raised)
        {
            float y = raised ? 169 : 179;
            int perSide = (count + 1) / 2;
            float width = Mathf.Min(82, 260f / perSide - 6);
            float offset = 166 + index / 2 * (width + 6);
            float center = 512 + (index % 2 == 0 ? -offset : offset);
            rect.anchorMin = new Vector2((center - width * .5f) / 1024, 1 - (y + width * .75f) / 576);
            rect.anchorMax = new Vector2((center + width * .5f) / 1024, 1 - (y - width * .75f) / 576);
        }
    }
}
