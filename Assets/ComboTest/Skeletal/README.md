# ComboTest 골격 애니메이션

Unity 6000.3.12f1에서 검증한 2D 파츠 애니메이션이다. 기존 `Runtime/Rig.json`, `Runtime/Combo.json`과 27개 스프라이트를 공유한다. 기준은 초당 20샘플, 200프레임, 10초다.

## 비교 재생

1. `Assets/Scenes/SkeletalComparison.unity`를 열고 Play를 누른다. Both에서 왼쪽은 기존 ComboPlayer, 오른쪽은 골격과 IK다. Rig와 JSON은 한 쪽만 확대한다. 기존 `AnimationPrototype.unity`는 그대로 사용할 수 있다.
2. Pause, Play, Reset, -1, +1과 시간 막대로 원하는 시점을 찾는다. 프레임 이동은 0.05초 단위다. Loop와 0.25·0.5·1·2배속을 선택할 수 있다. 오른쪽 Sequence 버튼에서 개별 동작을 고른다.
3. Windows Unity 에디터의 Play Mode에서 **Tools > Combo Test > Load Reference GIF**를 누르면 세 번째 칸이 열린다. 원본 JSON의 초 단위 위치와 GIF 프레임별 지연 시간을 사용한다. 파일 끝에서는 마지막 프레임을 유지한다. GIF는 에셋으로 복사하지 않으며 Play 종료 시 해제된다. 원본 시점이 없는 절차형 동작에서는 JSON과 GIF가 0초에 머문다.

## 다른 씬에서 재생

`FighterRig.prefab`을 배치하고 루트에 `MotionPlayer`를 추가한다. 기본적으로 BodyRig의 Library에 지정한 Sequence를 재생한다. 비교 씬은 MotionComparison이 이미 이 역할을 맡는다. 독립 플레이어는 게임 시간, 비교 씬은 실제 경과 시간을 사용한다.

```csharp
// 다른 컴포넌트의 Start 등 Awake가 끝난 시점에서 호출한다.
var player = GetComponent<ComboTest.Skeletal.MotionPlayer>();
player.loop = false;
player.SetSequence("Idle", "Charge", "Grab", "Knockdown", "Lift", "Spin", "Throw", "Recover");
player.playing = true;
```

`SetSequence`는 처음으로 이동하고 현재 재생 여부를 유지한다. `Seek(seconds)`는 양쪽 캐릭터를 같은 시점에 놓고 `Step(1)`은 한 프레임 이동 후 정지한다. 외부 타임라인을 사용할 때는 BodyRig.Initialize를 한 번 호출한 뒤 MotionSequence와 초 단위 시간을 BodyRig.Evaluate에 전달해도 된다. 카메라와 게임 판정은 골격에 포함하지 않는다.

## 동작 추가와 조합

| 동작 | 원본 프레임 또는 주기 |
| --- | --- |
| Idle / Charge / Grab | 0–22 / 23–32 / 33–39 |
| Knockdown / Mount / GroundPound | 40–48 / 49–62 / 63–111 |
| Lift / Spin / Throw / Recover | 112–133 / 134–159 / 160–177 / 178–199 |
| Walk / Run / Persuade | 제자리 절차형 20 / 14 / 32 프레임 |

- 먼저 MotionLibrary.asset을 복제하고 기존 Motions의 이름을 Sequence에 재배열한다. 연속 구간은 원본 타이밍을 유지한다. 떨어진 구간은 Blend Frames 동안 이전 끝 자세에서 전환한다. 기립과 누운 자세처럼 차이가 큰 조합은 중간 동작을 추가한다.
- 새 구간은 Motions에 고유 이름, Recorded, First(0부터), Frames(개수)를 지정하고 Timing 곡선을 0에서 1까지 증가하도록 편집한다. 기본 회전은 최단각이다. 여러 바퀴의 누적 각도를 기록한 구간만 Continuous Rotation을 켠다. Spin의 앞뒤 전환에는 원본의 방향 부호와 HeadBack 교체를 쓴다.
- 새 JSON은 기존 Rig의 파츠 순서와 ComboData 형식을 유지한다. 라이브러리의 Grab, Pin, Lift, Pivot, Recovery는 원본 프레임 기준이다. Hit 이벤트가 준비와 충격 시점을 결정한다. 하나의 녹화본에 접촉 구간이 여러 번 반복되면 해당 구간을 Sequence에서 재사용하거나 MotionSampler의 창 정의를 확장한다.
- MotionSampler는 위치와 각도를 단조 3차 보간한다. 몸통의 예비 동작과 무게 이동, 시차를 둔 머리·가방·목도리는 재생 이력 없이 계산한다. BodyRig는 발 고정 구간에 골반을 내리고 양손이 닿도록 상대 위치를 조절한다. 손 접촉 기준은 손목에서 로컬 +X로 Knuckles만큼 떨어진 지점이다.

## 캐릭터와 상대 교체

1. Adventurer.asset을 복제해 BodyRig의 Profile에 연결한다. Root 아래에 Pelvis, Spine, Chest, Neck, Head가 있고 양팔과 Scarf, Backpack은 Chest, 양다리는 Pelvis를 따른다. Near는 Left, Far는 Right로 바인딩한다. 시각 파츠는 각 관절의 Art 자식이다.
2. 기존 Artwork 슬롯을 우선 사용한다. 다른 파츠는 Rig.json의 200 PPU와 피벗, 팔의 +X 및 다리의 -Y 방향을 맞춘다. 손 모양·표정·시점처럼 기존 이미지로 표현하기 어려운 경우에만 그림을 추가한다. 신체 치수는 유닛 단위다. 프로필 또는 슬롯을 바꾼 뒤 재생을 다시 시작한다.
3. 기본 인형은 여섯 파츠다. Target Override에 스프라이트 한 장을 넣으면 단일 그림으로 교체한다. Target Scale은 균일 배율이다. Target 로컬 공간에서 ChestPoint와 HeadPoint는 잡기와 타격, LeftGripPoint와 RightGripPoint는 들기와 회전, BodyCenter와 GroundPoint는 대체 그림의 중심과 높이를 정한다. 극단적인 크기나 손잡이 간격에서는 양팔이 동시에 도달하도록 프로필을 조정한다.
4. 변경 후 잡기 33–48, 고정 54–110, 타격 71·81·91·101, 들기 117–159, 투척 160, 착지 178을 확인한다. 원본을 유지하려면 새 프리팹 변형과 새 프로필에 저장한다.

## Animator에서 사용

BodyRig 컴포넌트의 컨텍스트 메뉴에서 **Export AnimationClip**을 선택하고 Sequence 또는 개별 동작을 고른다. 별도 미리보기 씬에서 원본의 3배 주파수로 관절, 배율, 표시 상태, 정렬 순서를 샘플링한다. 생성된 .anim을 같은 관절 경로와 파츠를 가진 FighterRig 루트의 Animator에서 사용한다. 같은 인스턴스에 실시간 플레이어와 Animator가 동시에 값을 쓰지 않도록 한다. 클립에는 카메라, GIF, 판정 이벤트가 들어가지 않는다. 크기나 접촉점 변경을 실시간 반영하려면 MotionPlayer를 사용하고 고정 클립은 다시 내보낸다.

이 프로젝트는 분리된 경질 스프라이트를 사용한다. 별도 2D Animation 패키지 없이 평면 두 관절 IK와 프로필 슬롯으로 구현했다. 메시 변형이 필요할 때 Sprite Skin, 부위별 외형 조합이 늘어날 때 Sprite Library와 Resolver를 검토한다. 다른 프로젝트로 옮길 때는 Skeletal과 기존 Runtime 폴더 및 .meta를 함께 유지하고 렌더 파이프라인에 맞는 Sprite Material을 지정한다. GIF 도구는 Windows 에디터의 System.Drawing을 사용한다.
