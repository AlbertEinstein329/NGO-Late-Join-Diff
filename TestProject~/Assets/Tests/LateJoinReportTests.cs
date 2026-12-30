using System;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NgoLateJoinDiff.Tests
{
    /// <summary>What counts as a difference. No network here: it compares two plain objects.</summary>
    public class LateJoinReportTests
    {
        private Transform m_Early;
        private Transform m_Late;

        [SetUp]
        public void CreateTwoEqualDoors()
        {
            m_Early = CreateDoor();
            m_Late = CreateDoor();
        }

        [TearDown]
        public void DestroyDoors()
        {
            Object.DestroyImmediate(m_Early.gameObject);
            Object.DestroyImmediate(m_Late.gameObject);
        }

        [Test]
        public void EqualObjects() => AssertDifferences();

        [Test]
        public void SameChangeOnBoth()
        {
            m_Early.gameObject.SetActive(false);
            m_Late.gameObject.SetActive(false);
            AssertDifferences();
        }

        [Test]
        public void InactiveRoot()
        {
            m_Late.gameObject.SetActive(false);
            AssertDifferences("Door › active: early=true late=false");
        }

        [Test]
        public void InactiveChildOfInactiveRoot()
        {
            m_Early.gameObject.SetActive(false);
            m_Late.gameObject.SetActive(false);
            m_Early.Find("Panel").gameObject.SetActive(false);
            AssertDifferences("Door/Panel › active: early=false late=true");
        }

        [Test]
        public void DisabledRenderer()
        {
            m_Late.Find("Panel").GetComponent<Renderer>().enabled = false;
            AssertDifferences("Door/Panel › MeshRenderer.enabled: early=true late=false");
        }

        [Test]
        public void DisabledCollider()
        {
            m_Early.GetComponent<Collider>().enabled = false;
            AssertDifferences("Door › BoxCollider.enabled: early=false late=true");
        }

        [Test]
        public void DisabledCollider2D()
        {
            m_Late.Find("Shadow").GetComponent<Collider2D>().enabled = false;
            AssertDifferences("Door/Shadow › BoxCollider2D.enabled: early=true late=false");
        }

        [Test]
        public void SecondOfTwoComponentsOfTheSameType()
        {
            m_Late.GetComponents<BoxCollider>()[1].enabled = false;
            AssertDifferences("Door › BoxCollider[1].enabled: early=true late=false");
        }

        [Test]
        public void SecondOfTwoSiblingsWithTheSameName()
        {
            m_Late.Cast<Transform>().Last(child => child.name == "Hinge").gameObject.SetActive(false);
            AssertDifferences("Door/Hinge[1] › active: early=true late=false");
        }

        [Test]
        public void MissingObject()
        {
            Object.DestroyImmediate(m_Late.Find("Panel").gameObject);
            AssertDifferences("Door/Panel › exists: early=true late=false");
        }

        [Test]
        public void ExtraObject()
        {
            new GameObject("Debris").transform.SetParent(m_Late);
            AssertDifferences("Door/Debris › exists: early=false late=true");
        }

        [Test]
        public void MissingComponent()
        {
            Object.DestroyImmediate(m_Early.Find("Panel").GetComponent<Renderer>());
            AssertDifferences("Door/Panel › MeshRenderer.exists: early=false late=true");
        }

        [Test]
        public void NestedNetworkObjectIsNotPartOfItsParent()
        {
            var nested = new GameObject("Lock");
            nested.transform.SetParent(m_Late);
            nested.AddComponent<NetworkObject>();
            AssertDifferences();
        }

        [Test]
        public void ObjectThatOneClientDoesNotHave()
        {
            var report = new LateJoinReport();
            report.CompareObjects("Door", m_Early, null);
            Assert.That(report.Differences.Single().ToString(), Is.EqualTo("Door › exists: early=true late=false"));
        }

        private void AssertDifferences(params string[] expected)
        {
            var report = new LateJoinReport();
            report.CompareObjects("Door", m_Early, m_Late);
            Assert.That(report.Differences.Select(difference => difference.ToString()), Is.EqualTo(expected));
        }

        private static Transform CreateDoor()
        {
            var door = new GameObject("Door", typeof(BoxCollider), typeof(BoxCollider)).transform;
            AddChild("Panel", typeof(MeshRenderer));
            AddChild("Hinge", typeof(SphereCollider));
            AddChild("Hinge", typeof(SphereCollider));
            AddChild("Shadow", typeof(BoxCollider2D));
            return door;

            void AddChild(string name, Type component) => new GameObject(name, component).transform.SetParent(door);
        }
    }
}
