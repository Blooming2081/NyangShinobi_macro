# 게임 이미지 v3

65장 모두 원본 경로를 유지한다. 59장은 원본과 동일하며 사용자가 이름을 정리한 전체 화면 6장은 경로표에 원본과 현재 SHA-256을 각각 기록한다. 44장은 전체 화면, 13장은 미검증 부분 후보, 8장은 기존 역할과 픽셀이 같은 진단 매칭용이다. 25개 판정 사례는 화면 카탈로그의 기대 결과이며 158개 비교 영역은 입력에 사용하지 않는다. 원본 전체 화면에 닉네임·친구 이름 등이 포함될 수 있다. 원본 ZIP은 Git 및 배포에서 제외한다. 로컬 포터블에는 등록된 PNG가 들어가므로 공개 전 확인한다.

## 등록과 검증

- 실제 경로는 `path`, 표시명은 `displayName`, 고유 식별자는 `templateId`다. 예전 경로 형태의 ID를 파일명으로 사용하지 않는다. [출처별 해시](../data/asset_path_map.v0.1.json)와 [목록](../data/asset_overview.v0.1.csv)을 참조한다.
- 새 PNG는 원본 그대로 배치하고 manifest에 해시·크기·해상도·ID와 역할을, 경로표에 출처 및 전후 해시를 추가한다. 전체 화면 및 검증 전 후보에는 매칭을 허용하지 않는다. 실제 크기·검색 영역·오검출을 검증한 부분만 활성화한다.
- **의도적 변경** — 기존 인법 46장과 순위는 폐기했다. 하위·상위·극의 목록은 모두 비어 있다. 등록하려면 `assets/임무/인법/{하위,상위,극의}`에 넣고 manifest에 `role=skill`, `rank=lower/upper/extreme`, `variant=card/icon`을 지정한다. 검증된 ID만 기본 설정 `mission.skillPriorities`의 해당 등급 배열에 원하는 순서로 등록한다. 폴더명이나 파일명에서 순위를 유추하지 않는다.
- `python -B tools/generate_assets.py`로 파생 목록을 동기화하고 `python -B tools/validate_assets.py`, `python -B tools/validate_spec.py`로 확인한다. CI에는 원본 ZIP이 필요 없다. 새 목록 등록 후에는 초기 교체 전용 ZIP 대조를 사용하지 않는다.

## 촬영 순서

1. 다른 관문과 알림 상태의 홈, 임무 진입 직후 등급·입장 화면을 각각 확보한다. 노란 임무 배너(202×60)는 친구 목록과 운세에서도 유사도가 높아 가림 판정 전에는 사용할 수 없다.
2. 하위·상위·극의 선택 표시, 프리셋 목록 상단·하단과 1·2·10 적용 결과, 다음 관문 화살표 유무와 전환 전후를 찍는다.
3. 입장 직전과 첫 전투, 행동력 부족, 룰렛 전후, 레벨업, 일반 실패, 광고 없는 성공과 광고 복귀, 확인 후 화면을 찍는다.
4. 거울 속성·캐릭터 선택과 실패·재입장·성공·다음 층, 동일 캐릭터 비기 전후, 날짜 변경·후속 팝업·홈 복귀를 순서대로 기록한다. 480×1320 원본 PNG와 직전 모드를 보존한다.

## 교체 시점의 파일별 대응

| 실제 경로 | 템플릿 ID | 구분 |
|---|---|---|
| `assets/홈/전체화면/홈_기본.png` | `reference.home.main` | 전체 화면 |
| `assets/홈/버튼/임무.png` | `assets/images_nav/mission.png` | 후보 |
| `assets/홈/아이콘/홈_선택됨.png` | `reference.home.selected` | 후보 |
| `assets/홈/버튼/미션_우측목록.png` | `reference.home.quests` | 후보 |
| `assets/홈/전체화면/친구_목록_주고받기.png` | `reference.friends.list` | 전체 화면 |
| `assets/홈/전체화면/친구_주고받기_보상획득.png` | `reference.friends.rice_reward` | 전체 화면 |
| `assets/홈/전체화면/운세_최초확인_광고.png` | `reference.fortune.fortune_ad` | 전체 화면 |
| `assets/홈/버튼/하단_상점.png` | `reference.home.shop` | 후보 |
| `assets/홈/버튼/하단_네코저택.png` | `reference.home.estate` | 후보 |
| `assets/홈/버튼/하단_뽑기.png` | `reference.home.draw` | 후보 |
| `assets/홈/버튼/우측_친구.png` | `reference.home.friends` | 후보 |
| `assets/홈/버튼/우측_우편함.png` | `reference.home.mail` | 후보 |
| `assets/홈/버튼/우측_일일운세.png` | `reference.home.fortune` | 후보 |
| `assets/공통/제목/임무성공.png` | `assets/images_nav/mission_success_title.png` | 매칭 |
| `assets/공통/아이콘/임무성공_별3개.png` | `reference.result.success.stars3` | 후보 |
| `assets/공통/제목/임무실패_밝은제목.png` | `assets/images/image8.PNG` | 후보 |
| `assets/공통/제목/임무실패_어두운제목.png` | `assets/images_nav/mission_failed.png` | 매칭 |
| `assets/공통/제목/성장팁_팝업전체영역.png` | `reference.result.failure.tip` | 후보 |
| `assets/공통/전체화면/735층_실패_성장팁표시.png` | `reference.mission.failure_tip` | 전체 화면 |
| `assets/공통/전체화면/735층_실패_성장팁없음.png` | `reference.mission.failure_result` | 전체 화면 |
| `assets/임무/전체화면/임무_성공_별3개_2배보상표시.png` | `reference.mission.success.double` | 전체 화면 |
| `assets/공통/전체화면/시련_탑_합동_거울_목록.png` | `reference.home.trial_menu` | 전체 화면 |
| `assets/거울/아이콘/속성_화둔.png` | `assets/images_nav/mirror_fire.png` | 매칭 |
| `assets/거울/아이콘/속성_비둔.png` | `assets/images_nav/mirror_beast.png` | 매칭 |
| `assets/거울/아이콘/속성_풍둔.png` | `assets/images_nav/mirror_wind.png` | 매칭 |
| `assets/거울/아이콘/속성_토둔.png` | `assets/images_nav/mirror_earth.png` | 매칭 |
| `assets/거울/아이콘/속성_수둔.png` | `assets/images_nav/mirror_water.png` | 매칭 |
| `assets/거울/아이콘/속성_뇌둔.png` | `assets/images_nav/mirror_thunder.png` | 매칭 |
| `assets/거울/전체화면/뇌둔_도전층입장.png` | `assets/images_nav/mirror_entry_reference.png` | 전체 화면 |
| `assets/거울/전체화면/인법선택_후보1장.png` | `reference.mirror.cards_three_first` | 전체 화면 |
| `assets/거울/전체화면/인법선택_후보2장.png` | `reference.mirror.cards.two` | 전체 화면 |
| `assets/거울/전체화면/인법선택_후보3장.png` | `reference.mirror.cards_three_second` | 전체 화면 |
| `assets/거울/전체화면/인법선택_후보4장_특수카드포함.png` | `reference.mirror.cards_four_bigi` | 전체 화면 |
| `assets/거울/전체화면/전투_인법4칸_파란비기표시.png` | `reference.mirror.battle_hud` | 전체 화면 |
| `assets/거울/전체화면/전투_인법5칸_붉은비기표시.png` | `reference.mirror.battle.five` | 전체 화면 |
| `assets/시노비의탑/전체화면/도전층선택_입장.png` | `reference.shinobi_tower.floor_selection` | 전체 화면 |
| `assets/시노비의탑/전체화면/등장요마_시련조건.png` | `reference.shinobi_tower.conditions` | 전체 화면 |
| `assets/시노비의탑/전체화면/인법선택_4장중2장_첫회.png` | `reference.shinobi_tower.skill_selection` | 전체 화면 |
| `assets/시노비의탑/전체화면/142층_성공.png` | `reference.shinobi_tower.success_142` | 전체 화면 |
| `assets/합동강화/전체화면/30층_동료초대대기.png` | `reference.cooperative_training.floor30_no_companion` | 전체 화면 |
| `assets/합동강화/전체화면/27층_동료초대대기.png` | `reference.cooperative_training.floor27_no_companion` | 전체 화면 |
| `assets/합동강화/전체화면/친구목록_동료선택.png` | `reference.cooperative_training.companion_list` | 전체 화면 |
| `assets/합동강화/전체화면/27층_동료선택완료.png` | `reference.cooperative_training.companion_selected` | 전체 화면 |
| `assets/합동강화/전체화면/등장요마_시련조건.png` | `reference.cooperative_training.conditions` | 전체 화면 |
| `assets/합동강화/전체화면/인법선택_4장중2장.png` | `reference.cooperative_training.skill_selection` | 전체 화면 |
| `assets/합동강화/전체화면/전투진행.png` | `reference.cooperative_training.battle` | 전체 화면 |
| `assets/합동강화/전체화면/일시정지_포기또는계속.png` | `reference.cooperative_training.pause` | 전체 화면 |
| `assets/합동강화/전체화면/훈련종료또는계속진행_선택.png` | `reference.cooperative_training.training_continue` | 전체 화면 |
| `assets/합동강화/전체화면/27층_성공.png` | `reference.cooperative_training.success` | 전체 화면 |
| `assets/뽑기/전체화면/네코_닌자_뽑기.png` | `assets/images_nav/neko_ninja_summon.png` | 전체 화면 |
| `assets/뽑기/전체화면/네코_닌자_10회_결과.png` | `assets/images_nav/neko_ninja_result.png` | 전체 화면 |
| `assets/네코저택/전체화면/인술목록_연구알림있음.png` | `reference.estate.arts.badge` | 전체 화면 |
| `assets/네코저택/전체화면/공방_세곳모두_수령가능.png` | `reference.estate.workshop.ready` | 전체 화면 |
| `assets/네코저택/전체화면/공방_코인_보상획득.png` | `reference.estate.workshop.coins` | 전체 화면 |
| `assets/네코저택/전체화면/공방_장식품_보상획득.png` | `reference.estate.workshop.items` | 전체 화면 |
| `assets/네코저택/전체화면/공방_일부수령_정련석수령가능.png` | `reference.estate.workshop.partial` | 전체 화면 |
| `assets/네코저택/전체화면/연구_광고시청과인법연구_선택.png` | `reference.estate.research.ad` | 전체 화면 |
| `assets/네코저택/전체화면/연구_재료1개_보상획득.png` | `reference.estate.research.reward` | 전체 화면 |
| `assets/네코저택/전체화면/연구_광고없음_인법연구단독.png` | `reference.estate.research.single` | 전체 화면 |
| `assets/네코저택/전체화면/인술목록_연구알림없음.png` | `reference.estate.arts.clear` | 전체 화면 |
| `assets/홈/전체화면/운세_건강운평_광고재뽑기.png` | `reference.fortune.neutral_ad_reroll` | 전체 화면 |
| `assets/홈/전체화면/운세_이동운대길_광고재뽑기.png` | `reference.daily.fortune.travel_ad` | 전체 화면 |
| `assets/홈/제목/운세_이동운_문구.png` | `reference.daily.fortune.travel_text` | 후보 |
| `assets/홈/전체화면/운세_학업운소길_재화50.png` | `reference.fortune.small_luck_paid_draw` | 전체 화면 |
| `assets/시노비패스/전체화면/정련의길2_구매완료_보상목록.png` | `reference.shinobi_pass.rewards` | 전체 화면 |
