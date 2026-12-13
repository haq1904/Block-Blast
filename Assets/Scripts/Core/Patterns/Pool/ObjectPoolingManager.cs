using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Pool;

public enum PoolType
{
    ParticleSystem,
    GameObject,
    SoundFX
}

public class ObjectPoolingManager : MonoBehaviour, IPoolService
{

    private GameObject _emptyHolder;
    private GameObject _particleSystemEmpty;
    private GameObject _gameObjectEmpty;
    private GameObject _soundFXEmpty;

    private Dictionary<GameObject, ObjectPool<GameObject>> _objectPools;
    private Dictionary<GameObject, GameObject> _cloneToPrefabMap;
    private Dictionary<GameObject, PoolType> _cloneToPoolTypeMap;
    private Dictionary<PoolType, HashSet<GameObject>> _activeClonesByType;
    private readonly List<GameObject> _reclaimScratchBuffer = new List<GameObject>(64);
    private bool _isRegistered;

    protected void Awake()
    {
        if (ServiceLocator.TryGet<IPoolService>(out var existing) &&
            existing is UnityEngine.Object existingObj &&
            existingObj != null &&
            !ReferenceEquals(existing, this))
        {
            Debug.LogWarning("[ObjectPoolingManager] Duplicate IPoolService found. Destroying component.", this);
            if (Application.isPlaying)
            {
                Destroy(this);
            }
            else
            {
                DestroyImmediate(this);
            }
            return;
        }

        ServiceLocator.Register<IPoolService>(this);
        _isRegistered = true;

        EnsureCollectionsInitialized();
        SetupEmpties();
    }

    private void EnsureCollectionsInitialized()
    {
        if (_objectPools == null) _objectPools = new Dictionary<GameObject, ObjectPool<GameObject>>();
        if (_cloneToPrefabMap == null) _cloneToPrefabMap = new Dictionary<GameObject, GameObject>();
        if (_cloneToPoolTypeMap == null) _cloneToPoolTypeMap = new Dictionary<GameObject, PoolType>();
        if (_activeClonesByType == null)
        {
            _activeClonesByType = new Dictionary<PoolType, HashSet<GameObject>>(3)
            {
                { PoolType.ParticleSystem, new HashSet<GameObject>() },
                { PoolType.GameObject, new HashSet<GameObject>() },
                { PoolType.SoundFX, new HashSet<GameObject>() }
            };
        }
    }

    private void OnDestroy()
    {
        if (_isRegistered)
        {
            ServiceLocator.Unregister<IPoolService>(this);
            _isRegistered = false;
        }

        _objectPools?.Clear();
        _cloneToPrefabMap?.Clear();
        _cloneToPoolTypeMap?.Clear();
        if (_activeClonesByType != null)
        {
            foreach (var bucket in _activeClonesByType.Values)
            {
                bucket.Clear();
            }
            _activeClonesByType.Clear();
        }
        _reclaimScratchBuffer.Clear();
    }

    private void SetupEmpties()
    {
        if (_emptyHolder == null)
        {
            _emptyHolder = new GameObject("Object Pools");
            _emptyHolder.transform.SetParent(transform);
        }

        if (_particleSystemEmpty == null)
        {
            _particleSystemEmpty = new GameObject("Particle Systems");
            _particleSystemEmpty.transform.SetParent(_emptyHolder.transform);
        }

        if (_gameObjectEmpty == null)
        {
            _gameObjectEmpty = new GameObject("Game objects");
            _gameObjectEmpty.transform.SetParent(_emptyHolder.transform);
        }

        if (_soundFXEmpty == null)
        {
            _soundFXEmpty = new GameObject("Sound Effects");
            _soundFXEmpty.transform.SetParent(_emptyHolder.transform);
        }
    }

    private void CreatePool(GameObject prefab, Vector3 pos, Quaternion rot, PoolType poolType = PoolType.GameObject)
    {
        ObjectPool<GameObject> pool = new ObjectPool<GameObject>(
            createFunc: () => CreateObject(prefab, pos, rot, poolType),
            actionOnGet: OnGetObject,
            actionOnRelease: OnReleaseObject,
            actionOnDestroy: OnDestroyObject
            );

        _objectPools.Add(prefab, pool);
    }

    private GameObject CreateObject(GameObject prefab, Vector3 pos, Quaternion rot, PoolType poolType = PoolType.GameObject)
    {
        if (this == null || prefab == null) return null;

        bool wasActive = prefab.activeSelf;
        prefab.SetActive(false);

        GameObject parentObject = SetParentObject(poolType);
        Transform parentTransform = parentObject != null ? parentObject.transform : transform;
        GameObject obj = Instantiate(prefab, pos, rot, parentTransform);

        prefab.SetActive(wasActive);

        return obj;
    }

    private void OnGetObject(GameObject obj)
    {
        //optional get
    }

    private void OnReleaseObject(GameObject obj)
    {
        UntrackActiveClone(obj);
        if (obj != null)
        {
            obj.SetActive(false);
        }
    }

    private void OnDestroyObject(GameObject obj)
    {
        UntrackActiveClone(obj);
        if (obj != null)
        {
            _cloneToPrefabMap?.Remove(obj);
            _cloneToPoolTypeMap?.Remove(obj);
        }
    }

    private GameObject SetParentObject(PoolType poolType)
    {
        if (this == null) return null;
        SetupEmpties();

        switch (poolType)
        {
            case PoolType.ParticleSystem:
                return _particleSystemEmpty;
            case PoolType.GameObject:
                return _gameObjectEmpty;
            case PoolType.SoundFX:
                return _soundFXEmpty;
            default:
                return null;
        }
    }

    private T SpawnObject<T>(GameObject objToSpawn, Vector3 spawnPos, Quaternion spawnRot, PoolType poolType = PoolType.GameObject) where T : UnityEngine.Object
    {
        if (this == null || objToSpawn == null) return null;

        EnsureCollectionsInitialized();

        if (!_objectPools.ContainsKey(objToSpawn))
            CreatePool(objToSpawn, spawnPos, spawnRot, poolType);

        GameObject obj = null;
        const int maxDestroyedDiscardAttempts = 64;
        for (int attempt = 0; attempt < maxDestroyedDiscardAttempts; attempt++)
        {
            obj = _objectPools[objToSpawn].Get();
            if (obj != null) break;
        }

        if (obj == null)
        {
            obj = CreateObject(objToSpawn, spawnPos, spawnRot, poolType);
        }

        if (obj != null)
        {
            if (!_cloneToPrefabMap.ContainsKey(obj))
                _cloneToPrefabMap.Add(obj, objToSpawn);
            TrackActiveClone(obj, poolType);

            obj.transform.position = spawnPos;
            obj.transform.rotation = spawnRot;
            obj.SetActive(true);

            if (typeof(T) == typeof(GameObject))
                return obj as T;

            T component = obj.GetComponent<T>();
            if (component == null)
            {
                Debug.LogError($"The object {objToSpawn.name} doesn't have component type of {typeof(T)} ");
                return null;
            }
            return component;
        }
        return null;
    }

    public T SpawnObject<T>(T typePrefab, Vector3 spawnPos, Quaternion spawnRot, PoolType poolType = PoolType.GameObject) where T : Component
    {
        return SpawnObject<T>(typePrefab.gameObject, spawnPos, spawnRot, poolType);
    }

    public GameObject SpawnObject(GameObject typePrefab, Vector3 spawnPos, Quaternion spawnRot, PoolType poolType = PoolType.GameObject)
    {
        return SpawnObject<GameObject>(typePrefab, spawnPos, spawnRot, poolType);
    }

    public void ReturnObjectToPool(GameObject obj, PoolType poolType = PoolType.GameObject)
    {
        if (this == null || obj == null) return;
        if (!obj.activeSelf)
        {
            UntrackActiveClone(obj);
            return;
        }

        if (_cloneToPrefabMap != null && _cloneToPrefabMap.TryGetValue(obj, out GameObject prefab))
        {
            UntrackActiveClone(obj);
            GameObject parentObject = SetParentObject(poolType);
            if (parentObject != null && obj.transform.parent != parentObject.transform)
            {
                obj.transform.SetParent(parentObject.transform);
            }
            if (_objectPools != null && _objectPools.TryGetValue(prefab, out ObjectPool<GameObject> pool))
            {
                pool.Release(obj);
            }
            else
            {
                obj.SetActive(false);
            }
        }
        else
        {
            Debug.LogWarning($"Trying to return an object that is not pooled : {obj.name}");
        }
    }

    public void ReturnAllActiveToPool(PoolType poolType)
    {
        if (this == null || _activeClonesByType == null ||
            !_activeClonesByType.TryGetValue(poolType, out HashSet<GameObject> activeSet) ||
            activeSet.Count == 0)
        {
            return;
        }

        GameObject parentObject = SetParentObject(poolType);
        Transform poolParent = parentObject != null ? parentObject.transform : transform;

        _reclaimScratchBuffer.Clear();
        try
        {
            foreach (GameObject clone in activeSet)
            {
                _reclaimScratchBuffer.Add(clone);
            }

            // Pass 1: reclaim nested/reparented children before top-level pooled parents.
            for (int i = 0; i < _reclaimScratchBuffer.Count; i++)
            {
                GameObject obj = _reclaimScratchBuffer[i];
                if (obj == null)
                {
                    activeSet.Remove(obj);
                    _cloneToPrefabMap?.Remove(obj);
                    _cloneToPoolTypeMap?.Remove(obj);
                    continue;
                }

                if (obj.transform.parent != poolParent)
                {
                    ReclaimSingleActiveClone(obj, poolType, activeSet, poolParent);
                    _reclaimScratchBuffer[i] = null;
                }
            }

            // Pass 2: reclaim remaining top-level pooled objects.
            for (int i = 0; i < _reclaimScratchBuffer.Count; i++)
            {
                GameObject obj = _reclaimScratchBuffer[i];
                if (obj == null) continue;

                ReclaimSingleActiveClone(obj, poolType, activeSet, poolParent);
            }
        }
        finally
        {
            _reclaimScratchBuffer.Clear();
        }
    }

    private void ReclaimSingleActiveClone(
        GameObject obj,
        PoolType poolType,
        HashSet<GameObject> activeSet,
        Transform poolParent)
    {
        obj.transform.DOKill(false);
        obj.transform.localScale = Vector3.one;
        obj.transform.localRotation = Quaternion.identity;

        if (poolType == PoolType.ParticleSystem)
        {
            ParticleSystem ps = obj.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (obj.activeSelf)
        {
            ReturnObjectToPool(obj, poolType);
            return;
        }

        if (!activeSet.Remove(obj)) return;

        if (poolParent != null && obj.transform.parent != poolParent)
        {
            obj.transform.SetParent(poolParent);
        }

        if (_cloneToPrefabMap != null &&
            _cloneToPrefabMap.TryGetValue(obj, out GameObject prefab) &&
            _objectPools != null &&
            _objectPools.TryGetValue(prefab, out ObjectPool<GameObject> pool))
        {
            pool.Release(obj);
        }
    }

    private void TrackActiveClone(GameObject obj, PoolType poolType)
    {
        if (obj == null) return;
        EnsureCollectionsInitialized();

        if (_cloneToPoolTypeMap.TryGetValue(obj, out PoolType previousType) && previousType != poolType)
        {
            if (_activeClonesByType.TryGetValue(previousType, out HashSet<GameObject> prevSet))
            {
                prevSet.Remove(obj);
            }
        }

        _cloneToPoolTypeMap[obj] = poolType;
        if (_activeClonesByType.TryGetValue(poolType, out HashSet<GameObject> set))
        {
            set.Add(obj);
        }
    }

    private void UntrackActiveClone(GameObject obj)
    {
        if (obj == null || _activeClonesByType == null) return;

        if (_cloneToPoolTypeMap != null && _cloneToPoolTypeMap.TryGetValue(obj, out PoolType trackedType))
        {
            if (_activeClonesByType.TryGetValue(trackedType, out HashSet<GameObject> set))
            {
                set.Remove(obj);
            }
            return;
        }

        foreach (HashSet<GameObject> set in _activeClonesByType.Values)
        {
            set.Remove(obj);
        }
    }
}
