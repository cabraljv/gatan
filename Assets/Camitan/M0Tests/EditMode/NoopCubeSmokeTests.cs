using NUnit.Framework;
using UnityEngine;

namespace Camitan.M0.EditModeTests
{
    public sealed class NoopCubeSmokeTests
    {
        [Test]
        public void NoopEventSpawnsCube()
        {
            var host = new GameObject("Noop presenter host");
            GameObject spawnedCube = null;
            try
            {
                var presenter = host.AddComponent<NoopEventCubePresenter>();
                presenter.Handle(new NoopEvent());

                spawnedCube = presenter.SpawnedCube;
                Assert.That(spawnedCube, Is.Not.Null);
                Assert.That(spawnedCube.name, Is.EqualTo("Camitan Noop Cube"));
                Assert.That(spawnedCube.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            }
            finally
            {
                if (spawnedCube != null) Object.DestroyImmediate(spawnedCube);
                Object.DestroyImmediate(host);
            }
        }
    }

    public readonly struct NoopEvent { }

    public sealed class NoopEventCubePresenter : MonoBehaviour
    {
        public GameObject SpawnedCube { get; private set; }

        public void Handle(NoopEvent noopEvent)
        {
            SpawnedCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SpawnedCube.name = "Camitan Noop Cube";
        }
    }
}
