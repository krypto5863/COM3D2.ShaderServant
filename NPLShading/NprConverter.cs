using CM3D2.Serialization;
using CM3D2.Serialization.Files;
using System;
using System.IO;
using System.Linq;

namespace ShaderServant
{
	internal static class NprConverter
	{
		private const string NprMatFileNameTag = "_NPRMAT_";
		private const string NprShadersPrefix = "com3d2mod_";
		private const string NprShaderToggleSuffix = "_ON_SSKEYWORD";

		public static BinaryReader RewriteNprFileToNormalMateFile(BinaryReader reader, string mateFileName)
		{
			var hasNprTagInFilename = mateFileName.Contains(NprMatFileNameTag, StringComparison.OrdinalIgnoreCase);
			if (hasNprTagInFilename == false)
			{
				return reader;
			}

			if (!NprMaterialSwap(mateFileName, out var shaderName, out var shaderFile))
			{
				ShaderServant.PluginLogger.LogError($"{mateFileName} has NPR keyword but a shader could not be resolved!");
				return reader;
			}

#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Now reading NPR Material!");
#endif

			var oldPosition = reader.BaseStream.Position;
			reader.BaseStream.Position = 0;

			var serializer = new CM3D2Serializer();
			Mate mate;
			try
			{
				mate = serializer.Deserialize<Mate>(reader.BaseStream);
			}
			catch (Exception e)
			{
				ShaderServant.PluginLogger.LogError($"Couldn't read NPR material {mateFileName}, loading it unconverted: {e.Message}");
				reader.BaseStream.Position = oldPosition;
				return reader;
			}

			mate.material.shaderName = shaderName;
			mate.material.shaderFilename = shaderFile;

#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Fields set to {shaderName} {shaderFile}");
#endif

			SuffixToggleFloatProperties(mate);

			var newStream = new MemoryStream();
			serializer.Serialize(newStream, mate);

			newStream.Position = oldPosition;
			reader = new BinaryReader(newStream);

			return reader;
		}

		private static void SuffixToggleFloatProperties(Mate mate)
		{
			foreach (var property in mate.material.properties)
			{
#if DEBUG
				ShaderServant.PluginLogger.LogDebug($"{property.name} {property.type}");
#endif

				if (property.type.Equals("f", StringComparison.OrdinalIgnoreCase) &&
					property.name.Contains("Toggle"))
				{
					property.name += NprShaderToggleSuffix;
#if DEBUG
					ShaderServant.PluginLogger.LogDebug($"{property.type} renamed to {property.name}");
#endif
				}
			}
		}

		private static bool NprMaterialSwap(string mateFileName, out string shaderName, out string materialName)
		{
			//The shader name is whatever follows the last _NPRMAT_ tag, e.g. "foo_NPRMAT_bar.mate" -> "bar".
			var fileName = Path.GetFileNameWithoutExtension(mateFileName);
			var tagIndex = fileName.LastIndexOf(NprMatFileNameTag, StringComparison.OrdinalIgnoreCase);
			var shaderString = tagIndex < 0 ? string.Empty : fileName.Substring(tagIndex + NprMatFileNameTag.Length);

			materialName = NprShadersPrefix + shaderString;

			if (ShaderServant.TryFindLoadedMaterialByMaterialName(materialName, out var material) == false)
			{
				shaderName = string.Empty;
				materialName = string.Empty;
				return false;
			}

			shaderName = material.shader.name;
			return true;
		}
	}
}