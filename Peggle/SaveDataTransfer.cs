using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Sexy
{
    /// <summary>
    /// Port addition (Extra Options' Save Data page): moves a player between installs and editions as a ".peggle" file.
    /// <para>
    /// A player's progress is their userdata/user&lt;id&gt;.dat, but that file doesn't hold their name (users.dat does), and
    /// their high scores are entries under their name in the install's shared userdata/highscores.dat. So the export is
    /// a container of tagged chunks (little-endian, as the DataWriter writes):
    /// </para>
    /// <code>
    /// "PEGLSAVE"  magic (8 bytes)
    /// long        container version (1)
    /// chunks, to the end of the file: 4-byte ASCII tag, long payload length, payload
    ///   "NAME"  string: the player's name
    ///   "USER"  the user&lt;id&gt;.dat bytes, as saved
    ///   "HISC"  long count, then per entry: byte map (0 Peggle, 1 Nights), string level key, long score
    /// </code>
    /// Unknown chunks are skipped, so later versions can add some (saved games, other games' data). Saved games (.sav)
    /// aren't exported, nor the install's stat_*.dat (PopCap's play statistics, which the game never shows).
    /// A raw user&lt;id&gt;.dat is imported too, named after its file.
    /// </summary>
    public static class SaveDataTransfer
    {
        public const string EXTENSION = ".peggle";

        private static readonly byte[] MAGIC = Encoding.ASCII.GetBytes("PEGLSAVE");

        private const int CONTAINER_VERSION = 1;

        private const string TAG_NAME = "NAME";

        private const string TAG_USER = "USER";

        private const string TAG_HISCORES = "HISC";

        /// <summary>The most characters a player name has (NewUserDialog's edit widget).</summary>
        public const int MAX_NAME_CHARS = 7;

        /// <summary>A file picked for import: the player's name in it, their progress and their high scores.</summary>
        public class ImportData
        {
            public string mName = "";

            public byte[] mDetails;

            public List<(int thePack, string theLevel, int theScore)> mScores = new List<(int, string, int)>();
        }

        // ---------------------------------------------------------------- export

        /// <summary>thePlayer's export file (the current player is saved first, so the file is up to date).</summary>
        public static byte[] Export(ThunderballApp theApp, PlayerInfo thePlayer)
        {
            if (thePlayer == theApp.mPlayerInfo)
            {
                thePlayer.SaveIfDirty();
            }
            byte[] aDetails = ReadDetails(theApp, thePlayer);
            DataWriter aWriter = new DataWriter();
            aWriter.OpenMemory(0x400);
            aWriter.WriteBytes(MAGIC);
            aWriter.WriteLong(CONTAINER_VERSION);

            DataWriter aName = new DataWriter();
            aName.OpenMemory();
            aName.WriteString(thePlayer.mName);
            WriteChunk(aWriter, TAG_NAME, aName);

            WriteChunk(aWriter, TAG_USER, aDetails, aDetails.Length);

            List<(int thePack, string theLevel, int theScore)> aScores = theApp.mHighScoreMgr.GetPlayerEntries(thePlayer.mName);
            DataWriter aScoreData = new DataWriter();
            aScoreData.OpenMemory(0x100);
            aScoreData.WriteLong(aScores.Count);
            foreach ((int thePack, string theLevel, int theScore) anEntry in aScores)
            {
                aScoreData.WriteByte((byte)anEntry.thePack);
                aScoreData.WriteString(anEntry.theLevel);
                aScoreData.WriteLong(anEntry.theScore);
            }
            WriteChunk(aWriter, TAG_HISCORES, aScoreData);

            byte[] aFile = new byte[aWriter.GetDataLen()];
            Array.Copy(aWriter.GetDataPtr(), aFile, aFile.Length);
            return aFile;
        }

        /// <summary>The player's user&lt;id&gt;.dat; a profile never saved yet (no file) is written out as it is now.</summary>
        private static byte[] ReadDetails(ThunderballApp theApp, PlayerInfo thePlayer)
        {
            Buffer aBuffer = new Buffer();
            if (theApp.ReadBufferFromFile(thePlayer.DetailsFileName, ref aBuffer, false) && aBuffer.GetDataLen() > 0)
            {
                byte[] aData = new byte[aBuffer.GetDataLen()];
                Array.Copy(aBuffer.GetDataPtr(), aData, aData.Length);
                return aData;
            }
            DataWriter aWriter = new DataWriter();
            aWriter.OpenMemory(0x400);
            thePlayer.SyncDetails(new DataSync(aWriter));
            byte[] aDetails = new byte[aWriter.GetDataLen()];
            Array.Copy(aWriter.GetDataPtr(), aDetails, aDetails.Length);
            return aDetails;
        }

        private static void WriteChunk(DataWriter theWriter, string theTag, DataWriter thePayload)
        {
            WriteChunk(theWriter, theTag, thePayload.GetDataPtr(), thePayload.GetDataLen());
        }

        private static void WriteChunk(DataWriter theWriter, string theTag, byte[] thePayload, int theLength)
        {
            theWriter.WriteBytes(Encoding.ASCII.GetBytes(theTag));
            theWriter.WriteLong(theLength);
            theWriter.WriteBytes(thePayload, 0, theLength);
        }

        // ---------------------------------------------------------------- import

        /// <summary>
        /// Reads a picked file: a .peggle container, or a raw user&lt;id&gt;.dat (named after the file). Null with
        /// theError (already localized) when it isn't a Peggle Enhanced player.
        /// </summary>
        public static ImportData Parse(byte[] theData, string theFileName, out string theError)
        {
            theError = null;
            ImportData anImport;
            try
            {
                anImport = IsContainer(theData) ? ParseContainer(theData) : new ImportData
                {
                    mName = Path.GetFileNameWithoutExtension(theFileName ?? ""),
                    mDetails = theData,
                };
            }
            catch (DataReaderException)
            {
                anImport = null;
            }
            if (anImport == null || anImport.mDetails == null)
            {
                theError = SexyAppBase.Loc("This file isn't Peggle Enhanced save data.");
                return null;
            }
            int aVersion = anImport.mDetails.Length >= 4 ? BitConverter.ToInt32(anImport.mDetails, 0) : 0;
            if (aVersion > PlayerInfo.DETAILS_VERSION && aVersion < 0x100)
            {
                theError = SexyAppBase.Loc("This save data is from a newer version of Peggle Enhanced. Update the game to import it.");
                return null;
            }
            if (!IsValidDetails(anImport.mDetails))
            {
                theError = SexyAppBase.Loc("This file isn't Peggle Enhanced save data.");
                return null;
            }
            return anImport;
        }

        private static bool IsContainer(byte[] theData)
        {
            if (theData == null || theData.Length < MAGIC.Length + 4)
            {
                return false;
            }
            for (int i = 0; i < MAGIC.Length; i++)
            {
                if (theData[i] != MAGIC[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static ImportData ParseContainer(byte[] theData)
        {
            DataReader aReader = new DataReader();
            aReader.OpenMemory(theData, theData.Length, false);
            aReader.ReadBytesFromMem(MAGIC.Length);
            aReader.ReadLong();
            ImportData anImport = new ImportData();
            while (aReader.CanReadBytes(8))
            {
                string aTag = Encoding.ASCII.GetString(aReader.ReadBytesFromMem(4));
                int aLength = aReader.ReadLong();
                if (aLength < 0 || !aReader.CanReadBytes(aLength))
                {
                    throw new DataReaderException();
                }
                byte[] aPayload = aReader.ReadBytesFromMem(aLength);
                DataReader aChunk = new DataReader();
                aChunk.OpenMemory(aPayload, aPayload.Length, false);
                switch (aTag)
                {
                case TAG_NAME:
                    anImport.mName = aChunk.ReadString();
                    break;
                case TAG_USER:
                    anImport.mDetails = aPayload;
                    break;
                case TAG_HISCORES:
                    int aCount = aChunk.ReadLong();
                    for (int i = 0; i < aCount; i++)
                    {
                        int aPack = aChunk.ReadByte();
                        string aLevel = aChunk.ReadString();
                        int aScore = aChunk.ReadLong();
                        anImport.mScores.Add((aPack == 1 ? 1 : 0, aLevel, aScore));
                    }
                    break;
                }
            }
            return anImport;
        }

        /// <summary>Whether theDetails read as a user&lt;id&gt;.dat this version can load (as PlayerInfo.LoadDetails would).</summary>
        private static bool IsValidDetails(byte[] theDetails)
        {
            if (theDetails == null || theDetails.Length < 4)
            {
                return false;
            }
            // (SyncDetails quietly keeps a fresh profile for these, so they're checked first.)
            int aVersion = BitConverter.ToInt32(theDetails, 0);
            if (aVersion <= 0x12 || aVersion > PlayerInfo.DETAILS_VERSION)
            {
                return false;
            }
            try
            {
                DataReader aReader = new DataReader();
                aReader.OpenMemory(theDetails, theDetails.Length, false);
                new PlayerInfo().SyncDetails(new DataSync(aReader));
                return true;
            }
            catch (Exception e) when (e is DataReaderException || e is ArgumentException || e is IndexOutOfRangeException)
            {
                return false;
            }
        }

        /// <summary>theName as a player name can be typed (NewUserDialog: letters, digits and single spaces, 7 at most); "" when none of it can.</summary>
        public static string CleanName(string theName)
        {
            StringBuilder aName = new StringBuilder();
            foreach (char c in theName ?? "")
            {
                if (c == ' ' || (c < 0x80 && char.IsLetterOrDigit(c)))
                {
                    if (c == ' ' && (aName.Length == 0 || aName[aName.Length - 1] == ' '))
                    {
                        continue;
                    }
                    aName.Append(c);
                }
            }
            string aClean = aName.ToString().Trim();
            return aClean.Length > MAX_NAME_CHARS ? aClean.Substring(0, MAX_NAME_CHARS).TrimEnd() : aClean;
        }

        /// <summary>
        /// Adds theImport as a new player named theName (not already in the roster): their user&lt;id&gt;.dat, the roster,
        /// and their high scores, under theName, in this install's tables. Null if the name is taken.
        /// </summary>
        public static PlayerInfo Apply(ThunderballApp theApp, ImportData theImport, string theName)
        {
            PlayerInfo aPlayer = theApp.mProfileMgr.AddProfile(theName);
            if (aPlayer == null)
            {
                return null;
            }
            if (!theApp.WriteBytesToFile(aPlayer.DetailsFileName, theImport.mDetails, theImport.mDetails.Length))
            {
                theApp.mProfileMgr.DeleteProfile(theName);
                return null;
            }
            theApp.mProfileMgr.Save();
            if (theImport.mScores.Count > 0)
            {
                foreach ((int thePack, string theLevel, int theScore) anEntry in theImport.mScores)
                {
                    LevelInfo aLevel = theApp.mStageMgr.GetLevelInfoByName(anEntry.theLevel);
                    theApp.mHighScoreMgr.MergeEntry(anEntry.thePack, anEntry.theLevel, theName, anEntry.theScore, aLevel != null ? aLevel.mAceScore : -1);
                }
                theApp.mHighScoreMgr.Save();
            }
            return aPlayer;
        }
    }
}
