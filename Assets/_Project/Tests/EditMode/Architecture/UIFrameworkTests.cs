using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MergeTown.UI;
using NUnit.Framework;
using UnityEngine;

namespace MergeTown.Tests.Architecture
{
    public sealed class UIFrameworkTests
    {
        // 1. UIPanel 必须是普通 C# 类，不是 MonoBehaviour
        [Test]
        public void UIPanel_Must_Be_Plain_CSharp_Class()
        {
            Assert.AreEqual(typeof(object), typeof(UIPanel).BaseType);
            Assert.IsFalse(typeof(MonoBehaviour).IsAssignableFrom(typeof(UIPanel)));
        }

        // 2. UIPanel 的声明面不能出现 UnityEngine 类型
        [Test]
        public void UIPanel_Public_Surface_Must_Not_Expose_UnityEngine_Types()
        {
            Type type = typeof(UIPanel);
            var usedTypes = new List<Type>();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static |
                                       BindingFlags.DeclaredOnly;

            foreach (FieldInfo field in type.GetFields(flags))
            {
                usedTypes.Add(field.FieldType);
            }

            foreach (PropertyInfo property in type.GetProperties(flags))
            {
                usedTypes.Add(property.PropertyType);
            }

            foreach (MethodInfo method in type.GetMethods(flags))
            {
                usedTypes.Add(method.ReturnType);
                usedTypes.AddRange(method.GetParameters().Select(p => p.ParameterType));
            }

            var offenders = usedTypes
                .Where(t => t.Namespace != null &&
                            t.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal))
                .Select(t => t.FullName)
                .Distinct()
                .ToArray();

            Assert.IsEmpty(offenders, "UIPanel 不应暴露 Unity 类型: " + string.Join(", ", offenders));
        }

        // 3. UIView 必须是 MonoBehaviour 薄壳
        [Test]
        public void UIView_Must_Be_MonoBehaviour_Shell()
        {
            Assert.IsTrue(typeof(MonoBehaviour).IsAssignableFrom(typeof(UIView)));
        }
    }
}
