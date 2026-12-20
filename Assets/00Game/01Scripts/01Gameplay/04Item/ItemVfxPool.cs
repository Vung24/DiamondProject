using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public static class ItemVfxPool
{
    private const int MaxRetainedInstancesPerPrefab = 64;
    private static readonly Dictionary<int, Bucket> Buckets = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Buckets.Clear();

    public sealed class PersistentHandle
    {
        private Bucket bucket;
        private Entry entry;

        internal PersistentHandle(Bucket owner, Entry value)
        {
            bucket = owner;
            entry = value;
        }

        public void Release()
        {
            if (bucket == null || entry == null) return;
            bucket.Release(entry);
            bucket = null;
            entry = null;
        }
    }

    public static void Play(GameObject prefab, Transform anchor, float scale, SpriteRenderer sortingSource = null)
    {
        if (prefab == null || anchor == null) return;
        var bucket = GetBucket(prefab);

        var entry = bucket.Acquire(anchor, allowOverflow: true);
        if (entry == null) return;

        Prepare(entry, scale, sortingSource);

        float life = entry.PlayParticles();
        ScheduleRelease(bucket, entry, life);
    }

    public static void PlayAtWorldPosition(
        GameObject prefab,
        Transform anchor,
        Vector3 worldPosition,
        float scale,
        float life)
    {
        if (prefab == null || anchor == null) return;

        var bucket = GetBucket(prefab);
        var entry = bucket.Acquire(anchor, allowOverflow: true);
        if (entry == null) return;

        Prepare(entry, scale, null);
        entry.Instance.transform.position = worldPosition;
        entry.PlayParticles();
        ScheduleRelease(bucket, entry, Mathf.Max(0.01f, life));
    }

    private static void ScheduleRelease(Bucket bucket, Entry entry, float life)
    {
        int version = ++entry.PlayVersion;
        entry.ReturnTween = DOVirtual.DelayedCall(
            life,
            new ScheduledRelease(bucket, entry, version).Invoke);
    }

    private sealed class ScheduledRelease
    {
        private readonly Bucket bucket;
        private readonly Entry entry;
        private readonly int playVersion;

        public ScheduledRelease(Bucket bucket, Entry entry, int playVersion)
        {
            this.bucket = bucket;
            this.entry = entry;
            this.playVersion = playVersion;
        }

        public void Invoke()
        {
            if (entry.PlayVersion == playVersion) bucket.Release(entry);
        }
    }

    public static PersistentHandle AcquirePersistent(
        GameObject prefab,
        Transform anchor,
        float scale,
        SpriteRenderer sortingSource = null)
    {
        if (prefab == null || anchor == null) return null;

        var bucket = GetBucket(prefab);
        var entry = bucket.Acquire(anchor, allowOverflow: false);
        if (entry == null) return null;

        Prepare(entry, scale, sortingSource);
        entry.PlayPersistentParticles();
        return new PersistentHandle(bucket, entry);
    }

    private static Bucket GetBucket(GameObject prefab)
    {
        int key = prefab.GetInstanceID();
        if (!Buckets.TryGetValue(key, out var bucket))
            Buckets.Add(key, bucket = new Bucket(prefab));
        return bucket;
    }

    private static void Prepare(Entry entry, float scale, SpriteRenderer sortingSource)
    {
        entry.Instance.transform.localPosition = Vector3.zero;
        entry.Instance.transform.localRotation = Quaternion.identity;
        entry.Instance.transform.localScale = Vector3.one * scale;
        entry.ResetSorting(sortingSource);
    }

    internal sealed class Bucket
    {
        private readonly GameObject prefab;
        private readonly Stack<Entry> available = new();
        private int count;

        public Bucket(GameObject prefab) => this.prefab = prefab;

        public Entry Acquire(Transform anchor, bool allowOverflow)
        {
            Entry entry = null;
            while (available.Count > 0 && entry == null)
            {
                var candidate = available.Pop();
                if (candidate.Instance != null) entry = candidate;
                else count = Mathf.Max(0, count - 1);
            }

            if (entry == null)
            {
                if (!allowOverflow && count >= MaxRetainedInstancesPerPrefab) return null;
                entry = new Entry(Object.Instantiate(prefab, anchor));
                count++;
            }
            else entry.Instance.transform.SetParent(anchor, false);

            entry.InUse = true;
            entry.Instance.SetActive(true);
            return entry;
        }

        public void Release(Entry entry)
        {
            if (entry == null || !entry.InUse) return;
            entry.InUse = false;
            entry.ReturnTween = null;
            if (entry.Instance == null) { count = Mathf.Max(0, count - 1); return; }
            entry.StopParticles();

            if (count > MaxRetainedInstancesPerPrefab)
            {
                Object.Destroy(entry.Instance);
                count--;
                return;
            }

            entry.Instance.transform.SetParent(null, true);
            entry.Instance.SetActive(false);
            available.Push(entry);
        }
    }

    internal sealed class Entry
    {
        public readonly GameObject Instance;
        private readonly ParticleSystem[] particles;
        private readonly Renderer[] renderers;
        private readonly int[] baseOrders;
        private readonly int[] baseSortingLayers;
        private readonly bool[] baseLoops;
        public Tween ReturnTween;
        public int PlayVersion;
        public bool InUse;

        public Entry(GameObject instance)
        {
            Instance = instance;
            particles = instance.GetComponentsInChildren<ParticleSystem>(true);
            renderers = instance.GetComponentsInChildren<Renderer>(true);
            baseOrders = new int[renderers.Length];
            baseSortingLayers = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                baseOrders[i] = renderers[i].sortingOrder;
                baseSortingLayers[i] = renderers[i].sortingLayerID;
            }
            baseLoops = new bool[particles.Length];
            for (int i = 0; i < particles.Length; i++) baseLoops[i] = particles[i].main.loop;
        }

        public float PlayParticles()
        {
            float life = 2f;
            foreach (var particle in particles)
            {
                var main = particle.main;
                main.loop = false;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                life = Mathf.Max(life, main.duration + main.startLifetime.constantMax);
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particle.Play(true);
            }
            return life + 0.1f;
        }

        public void PlayPersistentParticles()
        {
            for (int i = 0; i < particles.Length; i++)
            {
                var particle = particles[i];
                var main = particle.main;
                main.loop = baseLoops[i];
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particle.Play(true);
            }
        }

        public void StopParticles()
        {
            foreach (var particle in particles)
                if (particle != null) particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        public void ResetSorting(SpriteRenderer source)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sortingLayerID = baseSortingLayers[i];
                renderers[i].sortingOrder = baseOrders[i];
                if (source == null) continue;
                renderers[i].sortingLayerID = source.sortingLayerID;
                renderers[i].sortingOrder += source.sortingOrder;
            }
        }
    }
}
