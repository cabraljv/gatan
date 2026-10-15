#nullable enable
using System;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    internal static class GrayboxMaterialFactory
    {
        private const string ResourcePath = "CamitanGrayboxUnlit";

        internal static Material Create(string name, Color color)
        {
            var shader = Resources.Load<Shader>(ResourcePath)
                ?? Shader.Find("Camitan/GrayboxUnlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("No supported shader was found for graybox rendering.");
            return new Material(shader) { name = name, color = color };
        }
    }
}
