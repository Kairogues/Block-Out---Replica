using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Data Assets")]
        [SerializeField] private LevelCatalog levelCatalog;
        [SerializeField] private ColorPalette colorPalette;
        [SerializeField] private int startLevelIndex;

        [Header("Scene References")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private BlockDragController dragController;
        [SerializeField] private BoardCameraController cameraController;

        public LevelCatalog LevelCatalog => levelCatalog;
        public ColorPalette ColorPalette => colorPalette;
        public GameSession Session { get; private set; }
        public int CurrentLevelIndex { get; private set; }
        public bool IsTimerPaused { get; set; }

        private void Start()
        {
            LoadLevel(startLevelIndex);
        }

        private void Update()
        {
            if (Session != null && !IsTimerPaused)
            {
                Session.Tick(Time.deltaTime);
            }
        }

        public void LoadLevel(int index)
        {
            if (levelCatalog == null || levelCatalog.Count == 0)
            {
                Debug.LogError("GameBootstrapper: LevelCatalog is missing or empty.");
                return;
            }

            int clampedIndex = Mathf.Clamp(index, 0, levelCatalog.Count - 1);
            LevelData levelData = levelCatalog.GetLevel(clampedIndex);
            if (levelData == null)
            {
                Debug.LogError($"GameBootstrapper: LevelData at index {clampedIndex} is null.");
                return;
            }

            CurrentLevelIndex = clampedIndex;
            LoadLevelData(levelData);
        }

        public void LoadLevelData(LevelData levelData)
        {
            if (levelData == null)
            {
                Debug.LogError("GameBootstrapper: Cannot load null LevelData.");
                return;
            }

            Session = new GameSession(levelData);
            IsTimerPaused = false;

            if (boardView != null)
            {
                boardView.BindSession(Session, colorPalette);
            }

            Camera gameplayCamera = cameraController != null
                ? cameraController.GetComponent<Camera>()
                : Camera.main;

            if (dragController != null)
            {
                dragController.Initialize(gameplayCamera, Session, boardView);
            }

            if (cameraController != null && boardView != null)
            {
                cameraController.FrameBounds(boardView.FramingBounds);
            }
        }

        public void RestartCurrentLevel()
        {
            if (Session == null)
            {
                return;
            }

            if (dragController != null)
            {
                dragController.ReleaseActiveDrag();
            }

            Session.Restart();
        }
    }
}
