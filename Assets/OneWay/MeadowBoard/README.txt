Meadow Board — Unity 2022.3 LTS / Unity 6 (URP 또는 Built-in)

1. Unity에서 Assets > Import Package > Custom Package...를 열고 MeadowBoard.unitypackage를 가져옵니다.
2. 스크립트 컴파일이 끝나면 Assets/OneWay/MeadowBoard/MeadowBoard.prefab이 자동으로 생성됩니다.
   자동 생성되지 않으면 Tools > OneWay > Create Meadow Board Prefab 메뉴를 실행합니다.
3. 프리팹을 Hierarchy에 드래그합니다. 보드의 지름은 약 10 Unity 유닛입니다.
4. 씬에 Directional Light와 Environment Lighting을 사용합니다. 금속 레일의 반사는 환경 반사 설정에 영향을 받습니다.

수동 회전
- GrassPivot의 Transform > Rotation > Y에 원하는 각도를 직접 입력하세요.
- 게임 코드에서는 MeadowGrassRotation.RotateByDegrees(float) 또는 SetAngle(float)를 호출해 제어할 수 있습니다.
- Angle 속성으로 현재 로컬 Y축 회전 각도(0 ~ 360도)를 확인할 수 있습니다.
- 돌 테두리, 산맥, 무대는 GrassPivot의 형제 오브젝트입니다.
- 같이 회전해야 할 소품을 GrassPivot의 하위 오브젝트로 넣으세요.

재질
- BaseColor: sRGB, Normal 및 AO: Linear
- 원본 텍스처 15장과 FBX를 포함합니다.
- 재질 거칠기는 Unity Smoothness(1 - Roughness)로 변환됩니다.
- 조명과 그림자는 Unity에서 계산합니다.
- Blender 카메라와 미리보기 조명은 이 패키지에 포함되지 않습니다.

현재 작업 환경에서는 Unity Editor를 실행할 수 없어 FBX 왕복 검증 및 패키지 구조를 검증했습니다.

