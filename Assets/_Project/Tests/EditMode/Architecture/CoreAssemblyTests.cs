using System.Linq;
using MergeTown.Core;
using NUnit.Framework;
using UnityEngine;

namespace MergeTown.Tests.Architecture
{
    public sealed class CoreAssemblyTests
    {
        [Test]
        public void Core_Assembly_Must_Not_Contain_MonoBehaviour()
        {
            var coreAssembly=typeof(CoreAssemblyMarker).Assembly;

            var offenders=coreAssembly.GetTypes()
                .Where(t=>typeof(MonoBehaviour).IsAssignableFrom(t))
                .Select(t=>t.FullName)
                .ToArray();

            Assert.IsEmpty(offenders,$"Core层出现了MonoBehaviour:{string.Join(",",offenders)}");
        }
    }
}