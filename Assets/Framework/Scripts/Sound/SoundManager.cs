using UnityEngine;

namespace GameBase
{
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [SerializeField] private SoundSO soundConfig;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioSource musicSource;

        private bool musicPaused;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;

            if (musicSource == null || musicSource == audioSource)
                musicSource = gameObject.AddComponent<AudioSource>();

            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
        }

        private void OnEnable()
        {
            GameEvents.OnMusicStateChanged += ApplyMusicState;
        }

        private void Start()
        {
            ApplyMusicState(GamePrefs.MusicEnable);
        }

        private void OnDisable()
        {
            GameEvents.OnMusicStateChanged -= ApplyMusicState;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Play(SoundId id)
        {
            if (!GamePrefs.SoundEnable || soundConfig == null || audioSource == null) return;
            if (!soundConfig.TryGetSound(id, out SoundData sound)) return;

            audioSource.pitch = sound.pitch;
            audioSource.PlayOneShot(sound.clip, sound.volume);
        }

        public void Stop()
        {
            if (audioSource != null) audioSource.Stop();
        }

        public void PlayBackgroundMusic()
        {
            ApplyMusicState(true);
        }

        public void StopBackgroundMusic()
        {
            if (musicSource == null) return;
            musicSource.Stop();
            musicPaused = false;
        }

        private void ApplyMusicState(bool enabled)
        {
            if (musicSource == null || soundConfig == null || soundConfig.BackgroundMusic == null) return;

            if (!enabled)
            {
                if (musicSource.isPlaying)
                {
                    musicSource.Pause();
                    musicPaused = true;
                }
                return;
            }

            if (musicSource.clip != soundConfig.BackgroundMusic)
            {
                musicSource.clip = soundConfig.BackgroundMusic;
                musicPaused = false;
            }

            musicSource.volume = soundConfig.BackgroundMusicVolume;
            if (musicSource.isPlaying) return;

            if (musicPaused)
                musicSource.UnPause();
            else
                musicSource.Play();

            musicPaused = false;
        }

        public void PlayTabHomeSound() => Play(SoundId.TabHome);
        public void PlayTabLockedSound() => Play(SoundId.TabLocked);
        public void PlayUISound() => Play(SoundId.UI);
        public void PlayItemUnlockSound() => Play(SoundId.ItemUnlock);
        public void PlayTapDiamondSound() => Play(SoundId.TapDiamond);
        public void PlayDiamondFilledSound() => Play(SoundId.DiamondFilled);
        public void PlayColorCompletedSound() => Play(SoundId.ColorCompleted);
        public void PlayBoardCompletedSound() => Play(SoundId.BoardCompleted);
        public void PlayWinSound() => Play(SoundId.Win);
        public void PlayOutOfTimeSound() => Play(SoundId.OutOfTime);
        public void PlayLoseSound() => Play(SoundId.Lose);
        public void PlayCoinSound() => Play(SoundId.Coin);
        public void PlayBuySuccessSound() => Play(SoundId.BuySuccess);
        public void PlayHardLevelSound() => Play(SoundId.HardLevel);
    }
}
