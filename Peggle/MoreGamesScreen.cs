using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using Microsoft.Xna.Framework;
using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// The More Games screen (Sexy::MoreGamesScreen, id 44): a full-screen ThunderDialog with Warren,
    /// a blurb and a scrolling list of game banners read from net_content/more_games.xml,
    /// plus a BACK button.
    /// </summary>
    public class MoreGamesScreen : ThunderDialog, INavHandler
    {
        public ThunderballApp mApp;                               // 0x128

        public ThunderButton mBackButton;                         // 0x12c

        public MoreGamesListWidget mListWidget;                   // 0x130

        public ThunderScrollWidget mScrollWidget;                 // 0x134

        public string mLexText = "";                              // 0x138

        // 0019888c
        public MoreGamesScreen(ThunderballApp theApp)
            : base(
#if PEGGLE_CONSOLE
                DialogId.DIALOG_CONSOLE_MORE_GAMES,
#else
                DialogId.DIALOG_CREDITS,
#endif
                true, SexyAppBase.Loc("More Games!"), "", "", 0)
        {
            mApp = theApp;
            mListWidget = new MoreGamesListWidget(theApp);
            mScrollWidget = new ThunderScrollWidget();
            AddWidget(mScrollWidget);
            mScrollWidget.AddWidget(mListWidget);
#if PEGGLE_CONSOLE
            mBackButton = BigMenuButton.MakeDialogButton(0, this, "Back");
#else
            Image orange = Res.IMAGE_BUTTON_ORANGE;
            int w = orange.mWidth;
            int h = orange.mHeight;
            mBackButton = new ThunderButton(orange, 0, this);
            mBackButton.mOverlayText = SexyAppBase.Loc("BACK"); // 0x138
            mBackButton.mButtonImage = orange;                  // 0x88
            mBackButton.mComponentImage = orange;               // 0xf8
            mBackButton.mWidth = w;
            mBackButton.mHeight = h / 2;
            mBackButton.mNormalRect = new TRect(0, 0, w, h / 2);
            mBackButton.mOverRect = new TRect(0, 0, w, h / 2);
            mBackButton.mDownRect = new TRect(0, h / 2, w, h / 2);
#endif
            AddWidget(mBackButton);
            LoadGames();
        }

        // 00198eb8
        /// <summary>
        /// Port: the catalog downloaded into the save folder (MoreGamesContent) comes first, the packaged one when
        /// there is none or its banners don't load; entries for Peggle itself (game="peggle") are left out. The
        /// original read net_content/&lt;res&gt;/ per language; the port's banners are identical across versions and
        /// untranslated, so the packaged ones live once at the content root.
        /// </summary>
        public void LoadGames()
        {
            if (mApp.mMoreGames?.Current is MoreGamesCatalog aDownloaded && LoadCatalog(aDownloaded))
            {
                return;
            }
            byte[] anXml = ContentFS.ReadAllBytes(CONTENT_DIR + "more_games.xml");
            if (anXml == null)
            {
                return;
            }
            try
            {
                LoadCatalog(MoreGamesCatalog.Parse(anXml));
            }
            catch (Exception e) when (e is XmlException or InvalidDataException)
            {
                Debug.OutputDebug("Packaged More Games catalog unreadable: {0}", e.Message);
            }
        }

        private const string CONTENT_DIR = "net_content/";

        private bool LoadCatalog(MoreGamesCatalog theCatalog)
        {
            List<(Image, string)> aRows = new List<(Image, string)>();
            try
            {
                foreach (MoreGamesEntry anEntry in theCatalog.mEntries)
                {
                    if (anEntry.IsThisGame)
                    {
                        continue;
                    }
                    Image anImage = theCatalog.mDirectory != null ?
                        new Image(ImageFileLoader.LoadFile(GlobalStaticVars.g.GraphicsDevice, Path.Combine(theCatalog.mDirectory, anEntry.mImage))) :
                        mApp.GetImage(CONTENT_DIR + anEntry.mImage, false);
                    if (anImage == null)
                    {
                        // The packaged catalog skips a missing banner, as the original did; a downloaded one is
                        // complete or not used.
                        if (theCatalog.mDirectory != null)
                        {
                            throw new IOException("Missing More Games banner: " + anEntry.mImage);
                        }
                        continue;
                    }
                    aRows.Add((anImage, GetPortLink(anEntry.mImage, anEntry.mLink)));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                foreach ((Image anImage, string _) in aRows)
                {
                    anImage.Dispose();
                }
                Debug.OutputDebug("More Games images unavailable: {0}", e.Message);
                return false;
            }
            foreach ((Image anImage, string aLink) in aRows)
            {
                mListWidget.AddRow(anImage, aLink);
            }
            mLexText = theCatalog.mText;
            return true;
        }

        /// <summary>
        /// Port addition: Some games have different links depending on their platform. This function
        /// returns the appropiate link for defined games.
        /// </summary>
        private static string GetPortLink(string theImageName, string theLink)
        {
            string aName = theImageName.ToLowerInvariant();
            string aWeb;
            string aMobile;
            if (aName.Contains("chuzzle2"))
            {
                aWeb = "https://store.steampowered.com/app/4157840/Chuzzle_2/";
                aMobile = "https://play.google.com/store/apps/details?id=com.raptisoft.Chuzzle2";
            }
            else { 
                return theLink;
            }
            if (OperatingSystem.IsAndroid())
            {
                return aMobile;
            }
            else
            {
                return aWeb;
            }
        }

        // 00199828
        public override void Dispose()
        {
            RemoveAllWidgets(true, true);
            base.Dispose();
        }

        // 0019997c
        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
#if PEGGLE_CONSOLE
            theWidth = 800;
            theHeight = 600;
#endif
            base.Resize(theX, theY, theWidth, theHeight);
#if PEGGLE_CONSOLE
            int listWidth = mWidth - 70;
            mListWidget.Resize(0, 0, listWidth, mListWidget.GetPreferredHeight());
            mScrollWidget.Resize(35, 140, listWidth, mHeight - 240);
            mBackButton.Resize((mWidth - 300) / 2, mHeight - 75, 300, 50);
#else
            int aGap = DIALOG_MORE_GAMES_GAP_X;
            int x = CHARACTER_IMAGE_STORY_SCREEN_OFFSET_X[7] + Res.IMAGE_WAREN_LARGE.mWidth + aGap;
            int y = GetTop() + Res.FONT_PLAINOUTLINE.GetHeight() * 3;
            int w = mWidth - x - aGap;
            mListWidget.Resize(0, 0, w, mListWidget.GetPreferredHeight());
            mScrollWidget.Resize(x, y, w, mHeight - y - mBackgroundInsets.mBottom);
            mBackButton.Move(MOREGAMES_BACK_BUTTON_X, MOREGAMES_BACK_BUTTON_Y);
#endif
        }

        // 00199ae4
        public override void ButtonDepress(int theId)
        {
#if PEGGLE_CONSOLE
            DoScrollOff(true);
            mApp.mMoreGamesScreen = null;
            if (mApp.mMainMenu != null) mApp.mWidgetManager.SetFocus(mApp.mMainMenu);
#else
            mApp.DoToMenu();
#endif
        }

        // 00199b1c
        public override void Draw(Graphics g)
        {
            base.Draw(g);
#if PEGGLE_CONSOLE
            g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
            g.SetColor(Color.White);
            g.WriteWordWrapped(new TRect(35, 70, mWidth - 70, 60), mLexText, -1, 0);
#else
#if PEGGLE_IPHONE
            // Port addition (ultrawide): Warren stays in the window's corner when it is wider than the game.
            Graphics aWide = g.Create();
            aWide.ClearClipRect();
            aWide.DrawImage(Res.IMAGE_WAREN_LARGE, CHARACTER_IMAGE_STORY_SCREEN_OFFSET_X[7] + GetLeftCornerShift(), CHARACTER_IMAGE_STORY_SCREEN_OFFSET_Y[7]);
#else
            g.DrawImage(Res.IMAGE_WAREN_LARGE, CHARACTER_IMAGE_STORY_SCREEN_OFFSET_X[7], CHARACTER_IMAGE_STORY_SCREEN_OFFSET_Y[7]);
#endif
            g.SetFont(Res.FONT_PLAINOUTLINE);
            g.SetColor(Color.White);
            g.WriteWordWrapped(new TRect(mScrollWidget.mX, GetTop(), mScrollWidget.mWidth, Res.FONT_PLAINOUTLINE.GetHeight() * 2), mLexText, -1, 0);
#endif
            TRect aRect = mScrollWidget.GetRect();
            aRect.Inflate(6, 6);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0, 0x7f));
            SexyUtil.MyDrawImageBox(g, aRect, Res.IMAGE_DLG_TEXTRECT);
            g.SetColorizeImages(false);
        }

        // ---------------------------------------------------------------- port addition: menu navigation

        /// <summary>Port addition (menu navigation): B is the back button.</summary>
        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back)
            {
                MenuNav.Press(mBackButton);
                return true;
            }
            return false;
        }
    }
}
