using System;
using System.IO;
using System.Linq;
using CraftAndRoll.Editor;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CraftAndRoll.Tests
{
    [TestFixture]
    public sealed class WorkshopTests
    {
        Catalog data;
        Solutions examples;

        [OneTimeSetUp]
        public void SetUp()
        {
            data=CraftAndRollGame.LoadCatalog();
            examples=JsonUtility.FromJson<Solutions>(File.ReadAllText(Path.Combine(Application.dataPath,"../Tools/Verification/Solutions.json")));
        }

        [Test] public void SceneContentAndAssets() => BuildChecks.Validate();
        [Test] public void FirstRide() => BuildChecks.CheckFirstRide();

        [Test]
        public void AllBlueprintsHaveValidIntermediateStates()
        {
            foreach(var level in data.plans)
            {
                var car=Array.Empty<Piece>();
                foreach(var step in level.lessons)
                {
                    car=car.Concat(step.parts).ToArray();
                    Assert.That(Assembly.Valid(car,level),Is.True,level.slug);
                }
                Assert.That(car.Length,Is.EqualTo(level.start.Length),level.slug);
            }
        }

        [Test]
        public void SavedAxleWalletAndDraftRoundTrip()
        {
            var save=new Progress(data);
            var bench=new Workbench(save,data.campaign[0]);
            Assert.IsNotEmpty(bench.Ready);
            Assert.IsTrue(bench.Mount(bench.sockets.Single(p=>p.x==4)));
            Assert.IsEmpty(bench.Ready);
            Assert.IsTrue(bench.Undo());
            Assert.IsNotEmpty(bench.Ready);
            Assert.IsTrue(bench.Undo(true));
            Assert.AreEqual(9,save.Complete(0,3));
            Assert.IsTrue(save.Grant("verified-item","gems_50"));
            Assert.IsTrue(save.Expand(data[Part.Wheel]));
            Assert.IsFalse(save.Expand(data[Part.Leg]));
            var reloaded=new Progress(data,JsonUtility.FromJson<Profile>(JsonUtility.ToJson(save.d)));
            var restored=new Workbench(reloaded,data.campaign[0]);
            Assert.IsEmpty(restored.Ready);
            Assert.IsTrue(restored.car.Last().steer);
            Assert.IsFalse(restored.car.Last().drive);
            Assert.AreEqual(3,reloaded.Quota(data[Part.Wheel]));
            Assert.IsFalse(reloaded.Grant("verified-item","gems_50"));
            Assert.AreEqual(65,reloaded.d.crystals);
        }

        [Test]
        public void AllWorkshopPartsAndPilotsHaveUsableRigs()
        {
            var owner=new GameObject("Rig test") {hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var camera=Art.Group(owner.transform,"Camera").gameObject.AddComponent<Camera>();
                camera.enabled=false;
                using var stage=new Workshop(owner.transform,camera,data);
                var save=new Progress(data);
                foreach(var level in data.plans)
                {
                    var bench=new Workbench(save,level);
                    stage.Sync(bench);
                    stage.Resize(844,605,132);
                    stage.Tick(.27f,.016f,true);
                    var p=stage.Project(new V(0,.1));
                    Assert.That(p.x,Is.InRange(0f,390f),level.slug);
                    Assert.That(p.y,Is.InRange(95f,635f),level.slug);
                }
                for(int i=0;i<data.uniforms.Length;i++)
                {
                    stage.Style(i,.5f);
                    stage.Resize(710,480,134);
                    stage.Tick(1,.1f,false);
                }
            }
            finally { Object.DestroyImmediate(owner); }
        }

        string Complete(Level level,Piece[] car)
        {
            Assert.IsTrue(Assembly.Valid(car,level),level.slug);
            var sim=new Trial(data,Track.For(level,car),car);
            var driver=new TestPilot();
            var lab=level.IsLab?new Experiment(level,sim):null;
            var tape=new Replay(sim);
            for(int i=0;i<9100 && sim.Active;i++)
            {
                driver.Input(sim,level);
                sim.Advance(); lab?.Sample(); tape.Capture();
            }
            Assert.AreEqual(Result.Won,sim.status,level.slug);
            Assert.AreEqual(3,sim.collected,level.slug);
            Assert.AreEqual(7,tape.Read(tape.End).stars,level.slug);
            Assert.AreEqual(0,tape.Read(0).stars,level.slug);
            return lab?.Award?.id;
        }

        [Test]
        public void EveryCampaignLevelHasAThreeStarSolution()
        {
            for(int i=0;i<data.campaign.Length;i++) Complete(data.campaign[i],examples.campaign[i].pieces);
        }

        [Test]
        public void EveryBlueprintCanCompleteItsOwnRoute()
        {
            foreach(var plan in data.plans) Complete(plan,plan.start);
        }

        [Test]
        public void AllNineExperimentBadgesAreEarnable()
        {
            for(int i=0;i<examples.lab.Length;i++)
            {
                var lab=data.lab[i/3];
                Assert.AreEqual(lab.goals[i%3].id,Complete(lab,examples.lab[i].pieces));
            }
        }
    }
}
