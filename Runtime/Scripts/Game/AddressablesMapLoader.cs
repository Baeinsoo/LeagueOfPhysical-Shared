using GameFramework;
using GameFramework.Runner;
using System;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace LOP
{
    /// <summary>
    /// Addressables 기반 맵 씬 로더. 클·서 동일 구현이라 LOP-Shared에 1벌로 둔다.
    /// (DI 등록은 use-side RoomLifetimeScope에서 — 정책은 use-side.)
    /// </summary>
    public class AddressablesMapLoader : IMapLoader
    {
        private AsyncOperationHandle<SceneInstance> handle;
        private bool unloadRequested;
        private Task release;

        /// <exception cref="OperationCanceledException">불러오는 중에 <see cref="UnloadAsync"/>가 불렸다. 뜬 씬은 이미 내렸다.</exception>
        public async Task LoadAsync(string mapId)
        {
            unloadRequested = false;
            release = null;
            handle = StartLoad(mapId);
            await handle.Task;

            if (unloadRequested)
            {
                await ReleaseAsync();
                throw new OperationCanceledException($"맵을 불러오는 중에 나갔다: {mapId}");
            }

            // handle.Task는 실패해도 예외 없이 끝난다 — 확인하지 않으면 맵 없이 판이 돈다.
            ThrowIfFailed(mapId, handle.Status == AsyncOperationStatus.Succeeded, handle.OperationException?.Message);
        }

        /// <summary>맵이 안 떴으면 판 시작을 막는다. 바닥이 없으면 캐릭터가 계속 떨어지고 서버가 되돌리길 반복한다.</summary>
        public static void ThrowIfFailed(string mapId, bool succeeded, string cause)
        {
            if (succeeded)
            {
                return;
            }
            throw new InvalidOperationException(
                $"맵 씬을 불러오지 못했다: {mapId} — {cause}. " +
                "에디터라면 Assets/Art 서브모듈이 클라가 가리키는 커밋과 같은지 확인할 것(git submodule update), " +
                "빌드라면 그 타깃의 어드레서블 카탈로그가 올라가 있는지 확인할 것.");
        }

        /// <summary>
        /// 맵을 내린다. 불러오는 중이면 다 뜨기를 기다려 내린다 — 재접속은 옛 맵이 치워진 뒤 새 판을 띄운다.
        /// 단, 파일을 내려받는 중이면 기다리지 않는다(느린 통신에서 방을 못 나간다). 그때는 <see cref="LoadAsync"/>가 나중에 내린다.
        /// </summary>
        public async Task UnloadAsync()
        {
            unloadRequested = true;
            if (handle.IsValid() && !handle.IsDone)
            {
                if (IsDownloading(handle))
                {
                    return;
                }
                await handle.Task;
            }
            await ReleaseAsync();
        }

        //  LoadAsync와 UnloadAsync가 같이 불러도 한 번만 내리고, 둘 다 그 끝을 기다린다.
        private Task ReleaseAsync() => release ??= ReleaseCoreAsync();

        private async Task ReleaseCoreAsync()
        {
            var loaded = handle;
            handle = default;
            if (!loaded.IsValid())
            {
                return;
            }
            if (loaded.Status != AsyncOperationStatus.Succeeded)
            {
                // 뜬 씬이 없으니 내릴 것도 없다 — 핸들만 놓는다.
                ReleaseFailed(loaded);
                return;
            }
            await UnloadSceneAsync(loaded);
        }

        protected virtual AsyncOperationHandle<SceneInstance> StartLoad(string mapId) => Addressables.LoadSceneAsync(mapId, LoadSceneMode.Additive);

        protected virtual bool IsDownloading(AsyncOperationHandle<SceneInstance> loading)
        {
            var status = loading.GetDownloadStatus();
            return status.DownloadedBytes < status.TotalBytes;
        }

        protected virtual void ReleaseFailed(AsyncOperationHandle<SceneInstance> failed) => Addressables.Release(failed);

        protected virtual Task UnloadSceneAsync(AsyncOperationHandle<SceneInstance> loaded) => Addressables.UnloadSceneAsync(loaded).Task;
    }
}
