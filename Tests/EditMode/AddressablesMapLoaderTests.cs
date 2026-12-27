using System;
using System.Threading;
using System.Threading.Tasks;
using LOP;
using NUnit.Framework;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

public class AddressablesMapLoaderTests
{
    // 맵이 안 뜨면 바닥이 없는 채 판이 돌아 캐릭터가 계속 떨어지고, 서버가 되돌리길 반복한다(2026-09-28).
    // 실패는 조용히 넘기지 말고 판 시작을 막아야 한다.
    [Test]
    public void 맵을_못_불러오면_어느_맵인지_적어_던진다()
    {
        var e = Assert.Throws<InvalidOperationException>(
            () => AddressablesMapLoader.ThrowIfFailed("Assets/Art/Scenes/DodgeMap.unity", false, "No Location found"));
        StringAssert.Contains("Assets/Art/Scenes/DodgeMap.unity", e.Message);
        StringAssert.Contains("No Location found", e.Message);
    }

    [Test]
    public void 불러왔으면_아무_일도_없다()
    {
        Assert.DoesNotThrow(() => AddressablesMapLoader.ThrowIfFailed("Assets/Art/Scenes/DodgeMap.unity", true, null));
    }

    private sealed class PendingScene : AsyncOperationBase<SceneInstance>
    {
        protected override void Execute() { }
        public void Finish(bool success) => Complete(default, success, success ? null : "끊김");
    }

    private sealed class Loader : AddressablesMapLoader
    {
        public readonly PendingScene Scene = new PendingScene();
        public int SceneUnloads;
        public int FailedReleases;
        private readonly ResourceManager resourceManager = new ResourceManager();

        //  실패는 다음 프레임의 갱신 때 알려진다 — 그 한 프레임을 흘린다.
        public void NextFrame() => typeof(ResourceManager)
            .GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(resourceManager, new object[] { 0.02f });

        protected override AsyncOperationHandle<SceneInstance> StartLoad(string mapId) => resourceManager.StartOperation(Scene, default);

        protected override void ReleaseFailed(AsyncOperationHandle<SceneInstance> failed) => FailedReleases++;

        protected override Task UnloadSceneAsync(AsyncOperationHandle<SceneInstance> handle)
        {
            SceneUnloads++;
            return Task.CompletedTask;
        }
    }

    private SynchronizationContext context;

    //  이어지는 코드가 다음 프레임을 기다리지 않게 한다(시험은 프레임이 안 흐른다).
    [SetUp]
    public void SetUp()
    {
        context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
    }

    [TearDown]
    public void TearDown() => SynchronizationContext.SetSynchronizationContext(context);

    private static void Settle(Task task) => Task.WaitAny(new[] { task }, 2000);

    [Test]
    public void 다_뜬_맵은_나갈_때_한_번_내린다()
    {
        var loader = new Loader();
        var load = loader.LoadAsync("맵");
        loader.Scene.Finish(true);
        Settle(load);
        Assert.AreEqual(TaskStatus.RanToCompletion, load.Status);
        Assert.AreEqual(0, loader.SceneUnloads);

        loader.UnloadAsync().GetAwaiter().GetResult();
        loader.UnloadAsync().GetAwaiter().GetResult();
        Assert.AreEqual(1, loader.SceneUnloads);
    }

    // 느린 통신에서 맵을 받는 사이 판이 끝나 방을 나갔을 때(2026-12-27) — 나가기는 기다리지 않고, 늦게 뜬 맵은 남지 않는다.
    [Test]
    public void 불러오는_중에_나가면_바로_나가고_늦게_뜬_맵은_스스로_내린다()
    {
        var loader = new Loader();
        var load = loader.LoadAsync("맵");

        Assert.IsTrue(loader.UnloadAsync().IsCompleted, "나가기가 다운로드를 기다리면 안 된다");
        Assert.AreEqual(0, loader.SceneUnloads);

        loader.Scene.Finish(true);
        Settle(load);
        Assert.AreEqual(1, loader.SceneUnloads);
        Assert.AreEqual(TaskStatus.Canceled, load.Status);
    }

    [Test]
    public void 불러오는_중에_나간_뒤_실패해도_취소로_끝난다()
    {
        var loader = new Loader();
        var load = loader.LoadAsync("맵");
        loader.UnloadAsync();
        loader.Scene.Finish(false);
        loader.NextFrame();
        Settle(load);
        Assert.AreEqual(0, loader.SceneUnloads);
        Assert.AreEqual(1, loader.FailedReleases);
        Assert.AreEqual(TaskStatus.Canceled, load.Status);
    }
}
