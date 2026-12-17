# Windows 정식 빌드와 Unity Relay

공개 저장소의 Unity Cloud 연결 항목은 비워 둡니다. 개발 PC에서는 Unity Services에서 기존 프로젝트에 연결하세요. GameBuild.Build는 프로젝트 ID가 비어 있으면 빌드를 중단합니다.

자동 배포 PC는 publisher.py 옆의 unity-local.json에서 cloudProjectId, organizationId, projectName을 읽어 전용 체크아웃에만 적용합니다. 배포 PC를 옮길 때는 이 파일과 배포 스크립트를 함께 이전하세요. 빌드 후 원본 설정을 복원하고 kart-online_Data/globalgamemanagers에 해당 프로젝트 ID가 포함된 경우에만 패키징합니다.
