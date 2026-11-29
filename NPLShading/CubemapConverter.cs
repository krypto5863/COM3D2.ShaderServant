using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShaderServant
{
	//Shamelessly (and lazily) taken from https://github.com/silver1145/scripts-com3d2/blob/main/scripts/npr_addition.cs
	public static class CubemapConverter
	{
		public static Cubemap ByTexture2D(Texture2D tempTex)
		{
			var ratio = (float)tempTex.width / tempTex.height;
			if (Math.Abs(ratio - 2) < 0.05)
			{
				return ByLatLongTexture2D(tempTex);
			}

			return Math.Abs(ratio - 1) < 0.05 ? BySphereTexture2D(tempTex) : ByCubeTexture2D(tempTex);
		}

		public static Cubemap ByCubeTexture2D(Texture2D sourceTex)
		{
			//Work on a flipped copy so the source texture is never mutated (it may be shared or re-used by the game).
			var tempTex = FlipPixels(sourceTex, false, true);
			try
			{
				return ByFlippedCubeTexture2D(tempTex);
			}
			finally
			{
				if (tempTex != sourceTex)
				{
					Object.Destroy(tempTex);
				}
			}
		}

		private static Cubemap ByFlippedCubeTexture2D(Texture2D tempTex)
		{
			if (Math.Round((float)tempTex.width / tempTex.height) == 6)
			{
				var everyW = (int)(tempTex.width / 6f);
				var cubeMapSize = Mathf.Min(everyW, tempTex.height);
				var cubemap = new Cubemap(cubeMapSize, TextureFormat.RGBA32, false);
				cubemap.SetPixels(tempTex.GetPixels(0, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveX);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.NegativeX);
				cubemap.SetPixels(tempTex.GetPixels(2 * cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveY);
				cubemap.SetPixels(tempTex.GetPixels(3 * cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.NegativeY);
				cubemap.SetPixels(tempTex.GetPixels(4 * cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveZ);
				cubemap.SetPixels(tempTex.GetPixels(5 * cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.NegativeZ);
				cubemap.Apply();
				return cubemap;
			}
			else if (Math.Round((float)tempTex.height / tempTex.width) == 6)
			{
				var everyH = (int)(tempTex.height / 6f);
				var cubeMapSize = Mathf.Min(tempTex.width, everyH);
				var cubemap = new Cubemap(cubeMapSize, TextureFormat.RGBA32, false);
				cubemap.SetPixels(tempTex.GetPixels(0, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveX);
				cubemap.SetPixels(tempTex.GetPixels(0, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeX);
				cubemap.SetPixels(tempTex.GetPixels(0, 2 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveY);
				cubemap.SetPixels(tempTex.GetPixels(0, 3 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeY);
				cubemap.SetPixels(tempTex.GetPixels(0, 4 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveZ);
				cubemap.SetPixels(tempTex.GetPixels(0, 5 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeZ);
				cubemap.Apply();
				return cubemap;
			}
			else if (Math.Abs((float)tempTex.width / tempTex.height - 4.0 / 3.0) < 0.05)
			{
				var everyW = (int)(tempTex.width / 4f);
				var everyH = (int)(tempTex.height / 3f);
				var cubeMapSize = Mathf.Min(everyW, everyH);
				var cubemap = new Cubemap(cubeMapSize, TextureFormat.RGBA32, false);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveY);
				cubemap.SetPixels(tempTex.GetPixels(0, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeX);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveZ);
				cubemap.SetPixels(tempTex.GetPixels(2 * cubeMapSize, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveX);
				cubemap.SetPixels(tempTex.GetPixels(3 * cubeMapSize, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeZ);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 2 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeY);
				cubemap.Apply();
				return cubemap;
			}
			else if (Math.Abs((float)tempTex.height / tempTex.width - 4.0 / 3.0) < 0.05)
			{
				var everyW = (int)(tempTex.width / 3f);
				var everyH = (int)(tempTex.height / 4f);
				var cubeMapSize = Mathf.Min(everyW, everyH);
				var cubemap = new Cubemap(cubeMapSize, TextureFormat.RGBA32, false);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 0, cubeMapSize, cubeMapSize), CubemapFace.PositiveY);
				cubemap.SetPixels(tempTex.GetPixels(0, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeX);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveZ);
				cubemap.SetPixels(tempTex.GetPixels(2 * cubeMapSize, cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.PositiveX);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 2 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeY);
				cubemap.SetPixels(tempTex.GetPixels(cubeMapSize, 3 * cubeMapSize, cubeMapSize, cubeMapSize), CubemapFace.NegativeZ);
				cubemap.Apply();
				return cubemap;
			}
			ShaderServant.PluginLogger.LogWarning($"Cannot be converted to Cubemap: {tempTex} ({tempTex.width}x{tempTex.height})");
			return null;
		}

		//Shared by the lat-long and sphere projections: for each face, the view directions at its four corners.
		private static readonly Vector3[][] FaceDirections =
		{
			new[] { new Vector3(-1f, 1f, -1f), new Vector3(1f, 1f, -1f), new Vector3(-1f, -1f, -1f), new Vector3(1f, -1f, -1f) },
			new[] { new Vector3(1f, 1f, 1f), new Vector3(-1f, 1f, 1f), new Vector3(1f, -1f, 1f), new Vector3(-1f, -1f, 1f) },
			new[] { new Vector3(1f, 1f, -1f), new Vector3(1f, 1f, 1f), new Vector3(1f, -1f, -1f), new Vector3(1f, -1f, 1f) },
			new[] { new Vector3(-1f, 1f, 1f), new Vector3(-1f, 1f, -1f), new Vector3(-1f, -1f, 1f), new Vector3(-1f, -1f, -1f) },
			new[] { new Vector3(-1f, 1f, -1f), new Vector3(-1f, 1f, 1f), new Vector3(1f, 1f, -1f), new Vector3(1f, 1f, 1f) },
			new[] { new Vector3(1f, -1f, -1f), new Vector3(1f, -1f, 1f), new Vector3(-1f, -1f, -1f), new Vector3(-1f, -1f, 1f) },
		};

		//The cubemap face that each FaceDirections entry fills.
		private static readonly CubemapFace[] ProjectedFaces =
		{
			CubemapFace.NegativeX, CubemapFace.PositiveX, CubemapFace.PositiveZ,
			CubemapFace.NegativeZ, CubemapFace.PositiveY, CubemapFace.NegativeY
		};

		private delegate Color Projection(Color[] srcPixels, int srcWidth, int srcHeight, Vector3 direction);

		// from https://assetstore.unity.com/packages/tools/utilities/panorama-to-cubemap-13616
		public static Cubemap ByLatLongTexture2D(Texture2D sourceTex)
		{
			var cubeMapSize = Mathf.Min((int)(sourceTex.width / 4f), (int)(sourceTex.height / 3f));
			return ByProjection(sourceTex, cubeMapSize, CalcProjectionLatLong);
		}

		//A square sphere-map (mirror ball) image.
		public static Cubemap BySphereTexture2D(Texture2D sourceTex)
		{
			return ByProjection(sourceTex, sourceTex.width / 2, CalcProjectionSphere);
		}

		private static Cubemap ByProjection(Texture2D sourceTex, int cubeMapSize, Projection projection)
		{
			if (cubeMapSize < 1)
			{
				ShaderServant.PluginLogger.LogWarning($"Cannot be converted to Cubemap, too small: {sourceTex} ({sourceTex.width}x{sourceTex.height})");
				return null;
			}

			//Read the source once; per-pixel GetPixel calls are far slower.
			var srcPixels = sourceTex.GetPixels();
			var cubemap = new Cubemap(cubeMapSize, TextureFormat.RGBA32, false);
			for (var faceIndex = 0; faceIndex < ProjectedFaces.Length; faceIndex++)
			{
				var facePixels = CreateFacePixels(srcPixels, sourceTex.width, sourceTex.height, cubeMapSize, faceIndex, projection);
				cubemap.SetPixels(facePixels, ProjectedFaces[faceIndex]);
			}
			cubemap.Apply();
			return cubemap;
		}

		private static Color[] CreateFacePixels(Color[] srcPixels, int srcWidth, int srcHeight, int texSize, int faceIndex, Projection projection)
		{
			var vDirA = FaceDirections[faceIndex];
			var rotDX1 = (vDirA[1] - vDirA[0]) / texSize;
			var rotDX2 = (vDirA[3] - vDirA[2]) / texSize;
			var dy = 1.0f / texSize;
			var fy = 0.0f;
			var facePixels = new Color[texSize * texSize];
			for (var y = 0; y < texSize; y++)
			{
				var xv1 = vDirA[0];
				var xv2 = vDirA[2];
				for (var x = 0; x < texSize; x++)
				{
					var v = (xv2 - xv1) * fy + xv1;
					v.Normalize();
					facePixels[y * texSize + x] = projection(srcPixels, srcWidth, srcHeight, v);
					xv1 += rotDX1;
					xv2 += rotDX2;
				}
				fy += dy;
			}
			return facePixels;
		}

		private static Color CalcProjectionLatLong(Color[] srcPixels, int srcWidth, int srcHeight, Vector3 vDir)
		{
			var theta = Mathf.Atan2(vDir.z, vDir.x);  // -π ～ +π (vertical rotation)
			var phi = Mathf.Acos(vDir.y);             //  0  ～ +π (horizontal rotation)

			while (theta < -Mathf.PI) theta += Mathf.PI + Mathf.PI;
			while (theta > Mathf.PI) theta -= Mathf.PI + Mathf.PI;

			var dx = theta / Mathf.PI * 0.5f + 0.5f;  // 0.0 ～ +1.0
			var dy = phi / Mathf.PI;                  // 0.0 ～ +1.0

			var px = Mathf.Clamp((int)(dx * srcWidth), 0, srcWidth - 1);
			var py = Mathf.Clamp((int)(dy * srcHeight), 0, srcHeight - 1);
			//GetPixels rows run bottom to top, while phi runs from the top.
			return srcPixels[(srcHeight - py - 1) * srcWidth + px];
		}

		private static Color CalcProjectionSphere(Color[] srcPixels, int srcWidth, int srcHeight, Vector3 vDir)
		{
			var sx = vDir.z;
			var sy = vDir.y;
			var sz = vDir.x;
			var m = 2.0f * Mathf.Sqrt(sx * sx + sy * sy + (sz + 1.0f) * (sz + 1.0f));
			var u = m > 0.001f ? sx / m + 0.5f : 0.5f;
			var v = m > 0.001f ? sy / m + 0.5f : 0.5f;

			var px = Mathf.Clamp((int)(u * srcWidth), 0, srcWidth - 1);
			var py = Mathf.Clamp((int)(v * srcHeight), 0, srcHeight - 1);
			return srcPixels[py * srcWidth + px];
		}

		private static Texture2D FlipPixels(Texture2D texture, bool flipX, bool flipY)
		{
			if (!flipX && !flipY)
			{
				return texture;
			}

			var width = texture.width;
			var height = texture.height;
			var source = texture.GetPixels();
			var flipped = new Color[source.Length];

			for (var y = 0; y < height; y++)
			{
				var sourceY = flipY ? height - 1 - y : y;
				for (var x = 0; x < width; x++)
				{
					var sourceX = flipX ? width - 1 - x : x;
					flipped[y * width + x] = source[sourceY * width + sourceX];
				}
			}

			var result = new Texture2D(width, height, TextureFormat.RGBA32, false)
			{
				name = texture.name
			};
			result.SetPixels(flipped);
			result.Apply();
			return result;
		}
	}
}