using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>The colors of the window around the board.</summary>
	public class ReversiThemeTest
	{
		private static double Luminance(Color color)
		{
			double Part(byte value)
			{
				var c = value / 255.0;
				return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
			}
			return 0.2126 * Part(color.R) + 0.7152 * Part(color.G) + 0.0722 * Part(color.B);
		}

		private static double Contrast(Color a, Color b)
		{
			var x = Luminance(a) + 0.05;
			var y = Luminance(b) + 0.05;
			return Math.Max(x, y) / Math.Min(x, y);
		}

		[Fact]
		public void EveryThemeIsReadableAndHasItsOwnName()
		{
			var themes = Enumerable.Range(0, ReversiTheme.Count).Select(ReversiTheme.get).ToArray();

			Assert.True(themes.Length >= 3);
			Assert.Equal(themes.Length, themes.Select(t => t.name).Distinct().Count());
			Assert.Equal(themes.Length, themes.Select(t => t.window.ToArgb()).Distinct().Count());
			foreach (var theme in themes)
			{
				Assert.False(string.IsNullOrEmpty(theme.name));
				Assert.True(Contrast(theme.text, theme.window) >= 4.5, theme.name + ": text on the window");
				Assert.True(Contrast(theme.text, theme.button) >= 4.5, theme.name + ": text on a button");
			}
		}

		[Theory]
		[InlineData(-1)]
		[InlineData(9999)]
		public void AnUnknownThemeIsTheStandardOne(int id)
		{
			Assert.Equal(ReversiTheme.get(0).name, ReversiTheme.get(id).name);
		}

		[Fact]
		public void TheThemeIsSavedAndAnOldFileHasTheStandardOne()
		{
			var serializer = new XmlSerializer(typeof(ReversiSetting));
			var text = new StringWriter();
			serializer.Serialize(text, new ReversiSetting { mTheme = 2 });

			Assert.Equal(2, ((ReversiSetting)serializer.Deserialize(new StringReader(text.ToString()))).mTheme);
			Assert.Equal(0, ((ReversiSetting)serializer.Deserialize(new StringReader("<ReversiSetting />"))).mTheme);
			var setting = new ReversiSetting { mTheme = 2 };
			setting.reset();
			Assert.Equal(0, setting.mTheme);
		}
	}
}
