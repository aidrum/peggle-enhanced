using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>Reads the text form of a Sexy bitmap font descriptor.</summary>
    internal sealed class FontDescriptor
    {
        private static readonly Regex sTokenizer = new Regex(
            """\G(?:(?:\s+|//[^\r\n]*|/\*[\s\S]*?\*/|,)+|('(?:\\[\s\S]|[^'\\])*'|"(?:\\[\s\S]|[^"\\])*"|[();]|[^\s,();'"]+))""",
            RegexOptions.CultureInvariant);

        private sealed record Value(string Text, List<Value> Items = null, bool Quoted = false)
        {
            public string Scalar => Items == null ? Text : throw new FormatException("Expected a scalar.");
            public int Integer => int.Parse(Scalar, CultureInfo.InvariantCulture);
            public char Character => Scalar.Length == 1 ? Scalar[0] : throw new FormatException("Expected a character.");
        }

        private readonly FontData mFont;
        private readonly Dictionary<string, Value> mDefinitions = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<char, char> mCharMap = new();
        private readonly Dictionary<FontLayer, Dictionary<char, CharData>> mGlyphs = new();
        private readonly Dictionary<FontLayer, Dictionary<uint, KerningInfo>> mKerning = new();
        private readonly Dictionary<string, Image> mImages = new(StringComparer.OrdinalIgnoreCase);

        private FontDescriptor(FontData theFont)
        {
            mFont = theFont;
        }

        internal static void Load(FontData theFont, byte[] theData)
        {
            // Legacy descriptors are Latin-1, while newer files can be Unicode with a BOM.
            using var aReader = new StreamReader(new MemoryStream(theData), Encoding.Latin1, true);
            new FontDescriptor(theFont).Read(aReader.ReadToEnd());
        }

        private static List<string> Tokenize(string theText)
        {
            List<string> aTokens = new();
            for (int i = 0; i < theText.Length;)
            {
                Match aMatch = sTokenizer.Match(theText, i);
                if (!aMatch.Success)
                {
                    throw new FormatException($"Invalid token at position {i}.");
                }
                if (aMatch.Groups[1].Success)
                {
                    aTokens.Add(aMatch.Groups[1].Value);
                }
                i += aMatch.Length;
            }
            return aTokens;
        }

        private static Value ReadValue(List<string> theTokens, ref int theIndex, int theDepth = 0)
        {
            if (theIndex == theTokens.Count || theDepth > 16)
            {
                throw new FormatException("Incomplete or deeply nested list.");
            }
            string aToken = theTokens[theIndex++];
            if (aToken == "(")
            {
                List<Value> anItems = new();
                while (theIndex < theTokens.Count && theTokens[theIndex] != ")")
                {
                    anItems.Add(ReadValue(theTokens, ref theIndex, theDepth + 1));
                }
                if (theIndex == theTokens.Count)
                {
                    throw new FormatException("Missing closing parenthesis.");
                }
                theIndex++;
                return new Value(null, anItems);
            }
            if (aToken == ")" || aToken == ";")
            {
                throw new FormatException($"Unexpected token '{aToken}'.");
            }
            if (aToken[0] != '\'' && aToken[0] != '"')
            {
                return new Value(aToken);
            }
            var aText = new StringBuilder();
            for (int i = 1; i < aToken.Length - 1; i++)
            {
                if (aToken[i] == '\\')
                {
                    i++;
                }
                aText.Append(aToken[i]);
            }
            return new Value(aText.ToString(), Quoted: true);
        }

        private void Read(string theText)
        {
            List<string> aTokens = Tokenize(theText);
            for (int i = 0; i < aTokens.Count;)
            {
                string aCommand = ReadValue(aTokens, ref i).Scalar;
                List<Value> anArgs = new();
                while (i < aTokens.Count && aTokens[i] != ";")
                {
                    anArgs.Add(ReadValue(aTokens, ref i));
                }
                if (i == aTokens.Count)
                {
                    throw new FormatException($"Missing semicolon after {aCommand}.");
                }
                i++;
                Apply(aCommand, anArgs);
            }

            if (mFont.mFontLayerList.Count == 0)
            {
                throw new FormatException("The descriptor has no layers.");
            }
            mFont.mCharMap = mCharMap.OrderBy(pair => pair.Key).ToArray();
            foreach (FontLayer aLayer in mFont.mFontLayerList)
            {
                aLayer.mCharData = mGlyphs[aLayer].Values.OrderBy(glyph => glyph.mChar).ToArray();
                aLayer.mKerningData = mKerning[aLayer].Values.OrderBy(pair => pair.mKey).ToArray();
                foreach (CharData aGlyph in aLayer.mCharData)
                {
                    aLayer.mMaxCharHeight = Math.Max(aLayer.mMaxCharHeight, aGlyph.mImageRect.mHeight);
                    aLayer.mDefaultHeight = Math.Max(aLayer.mDefaultHeight, aGlyph.mOffset.mY + aGlyph.mImageRect.mHeight);
                }
            }
        }

        private List<Value> GetList(Value theValue, int theLength = -1)
        {
            Value aValue = theValue;
            if (aValue.Items == null && !aValue.Quoted && mDefinitions.TryGetValue(aValue.Text, out Value aDefinition))
            {
                aValue = aDefinition;
            }
            if (aValue.Items == null || (theLength >= 0 && aValue.Items.Count != theLength))
            {
                throw new FormatException("Expected a list of matching length.");
            }
            return aValue.Items;
        }

        private void ForEachPair(List<Value> theArgs, int theStart, Action<Value, Value> theApply)
        {
            List<Value> aKeys = GetList(theArgs[theStart]);
            List<Value> aValues = GetList(theArgs[theStart + 1], aKeys.Count);
            for (int i = 0; i < aKeys.Count; i++)
            {
                theApply(aKeys[i], aValues[i]);
            }
        }

        private void Apply(string theCommand, List<Value> theArgs)
        {
            string aCommand = theCommand.ToUpperInvariant();
            int anArgCount = aCommand switch
            {
                "CREATELAYER" or "SETDEFAULTPOINTSIZE" => 1,
                "LAYERSETCHARWIDTHS" or "LAYERSETCHAROFFSETS" or "LAYERSETCHARORDERS" or "LAYERSETIMAGEMAP"
                    or "LAYERSETKERNINGPAIRS" or "LAYERSETEXINFO" => 3,
                _ => 2,
            };
            if (theArgs.Count != anArgCount)
            {
                throw new FormatException($"Incorrect argument count for {theCommand}.");
            }

            switch (aCommand)
            {
                case "DEFINE":
                    mDefinitions[theArgs[0].Scalar] = new Value(null, GetList(theArgs[1]));
                    return;
                case "SETCHARMAP":
                    ForEachPair(theArgs, 0, (key, value) => mCharMap[key.Character] = value.Character);
                    return;
                case "SETDEFAULTPOINTSIZE":
                    mFont.mDefaultPointSize = theArgs[0].Integer;
                    return;
                case "CREATELAYER":
                    string aName = theArgs[0].Scalar;
                    if (mFont.mFontLayerMap.ContainsKey(aName))
                    {
                        throw new FormatException($"Duplicate layer '{aName}'.");
                    }
                    var aNewLayer = new FontLayer(mFont) { mLayerName = aName };
                    mFont.mFontLayerMap.Add(aName, aNewLayer);
                    mFont.mFontLayerList.Add(aNewLayer);
                    mGlyphs.Add(aNewLayer, new());
                    mKerning.Add(aNewLayer, new());
                    return;
            }

            string aLayerName = theArgs[0].Scalar;
            if (!mFont.mFontLayerMap.TryGetValue(aLayerName, out FontLayer aLayer))
            {
                throw new FormatException($"Undefined layer '{aLayerName}'.");
            }
            Value aValue = theArgs[1];
            switch (aCommand)
            {
                case "LAYERSETIMAGE":
                    LoadImage(aLayer, aValue.Scalar);
                    break;
                case "LAYERSETCHARWIDTHS":
                case "LAYERSETCHAROFFSETS":
                case "LAYERSETCHARORDERS":
                case "LAYERSETIMAGEMAP":
                    ForEachPair(theArgs, 1, (key, value) => SetGlyph(aLayer, key.Character, value, aCommand));
                    break;
                case "LAYERSETKERNINGPAIRS":
                    ForEachPair(theArgs, 1, (key, value) =>
                    {
                        string aPair = key.Scalar;
                        if (aPair.Length != 2)
                        {
                            throw new FormatException("A kerning pair must contain two characters.");
                        }
                        uint aKey = ((uint)aPair[0] << 16) | aPair[1];
                        mKerning[aLayer][aKey] = new KerningInfo { mKey = aKey, mOffset = short.Parse(value.Scalar, CultureInfo.InvariantCulture) };
                    });
                    break;
                case "LAYERSETEXINFO":
                    aLayer.mExInfo ??= new();
                    ForEachPair(theArgs, 1, (key, value) => aLayer.mExInfo[key.Scalar] = value.Scalar);
                    break;
                case "LAYERREQUIRETAGS":
                    aLayer.mRequiredTags.AddRange(GetList(aValue).Select(tag => tag.Scalar.ToUpperInvariant()));
                    break;
                case "LAYEREXCLUDETAGS":
                    aLayer.mExcludedTags.AddRange(GetList(aValue).Select(tag => tag.Scalar.ToUpperInvariant()));
                    break;
                case "LAYERSETCOLORMULT": aLayer.mColorMult = GetColor(aValue); break;
                case "LAYERSETCOLORADD": aLayer.mColorAdd = GetColor(aValue); break;
                case "LAYERSETOFFSET": aLayer.mOffset = GetPoint(aValue); break;
                case "LAYERSETDRAWMODE": aLayer.mDrawMode = aValue.Integer; break;
                case "LAYERSETSPACING": aLayer.mSpacing = aValue.Integer; break;
                case "LAYERSETMINPOINTSIZE": aLayer.mMinPointSize = aValue.Integer; break;
                case "LAYERSETMAXPOINTSIZE": aLayer.mMaxPointSize = aValue.Integer; break;
                case "LAYERSETPOINTSIZE": aLayer.mPointSize = aValue.Integer; break;
                case "LAYERSETASCENT": aLayer.mAscent = aValue.Integer; break;
                case "LAYERSETASCENTPADDING": aLayer.mAscentPadding = aValue.Integer; break;
                case "LAYERSETHEIGHT": aLayer.mHeight = aValue.Integer; break;
                case "LAYERSETLINESPACINGOFFSET": aLayer.mLineSpacingOffset = aValue.Integer; break;
                case "LAYERSETBASEORDER": aLayer.mBaseOrder = aValue.Integer; break;
                case "LAYERSETALPHACORRECTION": aLayer.mUseAlphaCorrection = aValue.Integer != 0; break;
                default: throw new FormatException($"Unknown command '{theCommand}'.");
            }
        }

        private void LoadImage(FontLayer theLayer, string thePath)
        {
            string aDirectory = Path.GetDirectoryName(mFont.mSourceFile);
            string aPath = ContentFS.Normalize(Path.Combine(aDirectory ?? "", thePath));
            if (!mImages.TryGetValue(aPath, out Image anImage))
            {
                anImage = mFont.mApp.GetImage(aPath, true);
                mImages.Add(aPath, anImage);
            }
            theLayer.mImagePath = aPath;
            theLayer.mImage = anImage;
        }

        private void SetGlyph(FontLayer theLayer, char theChar, Value theValue, string theCommand)
        {
            Dictionary<char, CharData> aGlyphs = mGlyphs[theLayer];
            aGlyphs.TryGetValue(theChar, out CharData aGlyph);
            aGlyph.mChar = theChar;
            switch (theCommand)
            {
                case "LAYERSETCHARWIDTHS": aGlyph.mWidth = theValue.Integer; break;
                case "LAYERSETCHAROFFSETS": aGlyph.mOffset = GetPoint(theValue); break;
                case "LAYERSETCHARORDERS": aGlyph.mOrder = theValue.Integer; break;
                case "LAYERSETIMAGEMAP":
                    List<Value> aRect = GetList(theValue, 4);
                    aGlyph.mImageRect = new TRect(aRect[0].Integer, aRect[1].Integer, aRect[2].Integer, aRect[3].Integer);
                    break;
            }
            aGlyphs[theChar] = aGlyph;
        }

        private TPoint GetPoint(Value theValue)
        {
            List<Value> aPoint = GetList(theValue, 2);
            return new TPoint(aPoint[0].Integer, aPoint[1].Integer);
        }

        private Color GetColor(Value theValue)
        {
            List<Value> aColor = GetList(theValue, 4);
            return new Color(Channel(aColor[0]), Channel(aColor[1]), Channel(aColor[2]), Channel(aColor[3]));
        }

        private static int Channel(Value theValue)
        {
            float aChannel = float.Parse(theValue.Scalar, CultureInfo.InvariantCulture);
            return (int)MathF.Round(Math.Clamp(aChannel, 0f, 1f) * 255f);
        }
    }
}
