using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameBase
{
    public enum SoundId
    {
        UI,
        TabHome,
        TabLocked,
        ItemUnlock,
        TapDiamond,
        ColorCompleted,
        BoardCompleted,
        Win,
        OutOfTime,
        Lose,
        Coin,
        BuySuccess,
        HardLevel,
        DiamondFilled
    }

    [Serializable]
    public class SoundData
    {
        public SoundId id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.1f, 3f)] public float pitch = 1f;
    }

    [CreateAssetMenu(fileName = "SoundSO", menuName = "Game/Sound Config")]
    public class SoundSO : ScriptableObject
    {
        [SerializeField] private List<SoundData> sounds = new List<SoundData>();
        [Header("Background Music")]
        [SerializeField] private AudioClip backgroundMusic;
        [SerializeField, Range(0f, 1f)] private float backgroundMusicVolume = 1f;
        [SerializeField] private AudioClip[] comboVoices = Array.Empty<AudioClip>();

        public IReadOnlyList<SoundData> Sounds => sounds;
        public AudioClip BackgroundMusic => backgroundMusic;
        public float BackgroundMusicVolume => backgroundMusicVolume;

        public AudioClip GetComboVoice(int milestoneIndex)
        {
            return milestoneIndex >= 0 && milestoneIndex < comboVoices.Length
                ? comboVoices[milestoneIndex]
                : null;
        }

        private Dictionary<SoundId, SoundData> soundLookup;

        public bool TryGetSound(SoundId id, out SoundData sound)
        {
            BuildLookupIfNeeded();
            return soundLookup.TryGetValue(id, out sound) && sound.clip != null;
        }

        private void BuildLookupIfNeeded()
        {
            if (soundLookup != null) return;

            soundLookup = new Dictionary<SoundId, SoundData>();
            foreach (SoundData sound in sounds)
            {
                if (sound == null || soundLookup.ContainsKey(sound.id)) continue;
                soundLookup.Add(sound.id, sound);
            }
        }

        private void OnValidate()
        {
            SyncAllSoundIds();
            soundLookup = null;
        }

        [ContextMenu("Sync All Sound IDs")]
        private void SyncAllSoundIds()
        {
            if (sounds == null) sounds = new List<SoundData>();

            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (sounds.Exists(sound => sound != null && sound.id == id)) continue;
                sounds.Add(new SoundData { id = id });
            }
        }
    }
}
