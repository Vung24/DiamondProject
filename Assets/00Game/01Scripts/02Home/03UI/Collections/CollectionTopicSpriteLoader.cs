using System;
using System.Collections.Generic;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DongA.UI
{
    /// <summary>
    /// Owns the Addressables handles for the currently opened Collection topic.
    /// No picture is requested until LoadTopic is called by the topic popup.
    /// </summary>
    public sealed class CollectionTopicSpriteLoader : MonoBehaviour
    {
        private readonly List<AsyncOperationHandle<Sprite>> handles =
            new List<AsyncOperationHandle<Sprite>>();

        private AlbumTopicData currentTopic;
        private int requestVersion;

        public void LoadTopic(
            AlbumTopicData topic,
            Action<AlbumPictureData, Sprite> onPictureLoaded)
        {
            ReleaseTopic();
            if (topic?.Pictures == null) return;

            currentTopic = topic;
            int version = requestVersion;

            foreach (var picture in topic.Pictures)
            {
                if (picture == null) continue;

                AlbumPictureData requestedPicture = picture;
                var handle = Addressables.LoadAssetAsync<Sprite>(
                    LevelThumbnailAddress.GetSpriteKey(
                        LevelThumbnailType.Campaign,
                        requestedPicture.LevelNumber));

                handles.Add(handle);
                handle.Completed += operation =>
                {
                    if (this == null || version != requestVersion ||
                        !ReferenceEquals(currentTopic, topic))
                        return;

                    if (operation.Status == AsyncOperationStatus.Succeeded &&
                        operation.Result != null)
                    {
                        onPictureLoaded?.Invoke(requestedPicture, operation.Result);
                        return;
                    }

                    Debug.LogWarning(
                        $"[Album] Could not load picture '{requestedPicture.Id}' " +
                        $"(level {requestedPicture.LevelNumber}) for topic '{topic.Id}'.",
                        this);
                };
            }
        }

        public void ReleaseTopic()
        {
            requestVersion++;
            currentTopic = null;

            foreach (var handle in handles)
            {
                if (handle.IsValid()) Addressables.Release(handle);
            }

            handles.Clear();
        }

        private void OnDestroy()
        {
            ReleaseTopic();
        }
    }
}
