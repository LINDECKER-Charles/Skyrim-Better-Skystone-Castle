ScriptName BSC_ConfigMenu Extends SKI_ConfigBase
{Mod configuration menu. It needs SkyUI: without it this script does not load and the castle works as usual.}

GlobalVariable Property PreviewAll Auto
{1 while every piece of the hall is shown, whether the player owns it or not.}
FormList Property Exhibits Auto
{Chests and maps of the installed patches. They sign up when the player enters the hall.}

; Not variables: a save made before they existed would leave them empty.
String Property ProgressPage = "Castle Progress" AutoReadOnly Hidden
String Property StaffPage = "Staff" AutoReadOnly Hidden
String Property VipPage = "VIP Quarters" AutoReadOnly Hidden
; The titles of the decoration themes, in the order of their numbers. Literals, never read from the controller: on the first load of an
; older save, a reference that the plugin has just added may not have its script yet. The audit compares them with the titles.
String Property Theme1Page = "Hall of the Dragon Hunters" AutoReadOnly Hidden
String Property Theme2Page = "Imperial Court" AutoReadOnly Hidden
String Property Theme3Page = "Dwemer Arcanum" AutoReadOnly Hidden

Int PreviewOption = -1
Int FreeOption = -1
Int BuildAllOption = -1
Int StartOverOption = -1
Int CastleOption = -1
Int SectionsBackOption = -1
Int MerchantsBackOption = -1
Int StaffBackOption = -1
; Set by ForgetOptions before any page shows: a menu of an older save leaves the variables it did not have at 0.
Int RefreshOption
Int FollowOption
Int ThemeCountOption
Int ThemeOwnAllOption
Int ThemeBackOption
Int StatusOption
Int BathOption
Int ArmoryOption
Int LibraryOption
; Number of the theme on the page, 0 on the other pages.
Int PageTheme

; Purchases on the page, and the option of each.
BSC_Purchase[] Listed
Int[] ListedOptions
Int ListedCount
; Option of each bed of the VIP Quarters.
Int[] BedOptions

; The exhibits wait for the menu to close.
Bool PreviewAsked
; Text and page of the last action that waits for it. Its option says so, even after the page was drawn again.
String LastAction
String LastPage
String ShownPage

; The menu of a save made by an earlier version is updated too: SkyUI calls OnVersionUpdate for both. Raise it whenever a page, or a variable
; that must not keep its old value, changes.
Int Function GetVersion()
	Return 8
EndFunction

Event OnVersionUpdate(Int a_version)
	PreviewAsked = False
	LastAction = ""
	LastPage = ""
	Pages = new String[7]
	Pages[0] = "Developer"
	Pages[1] = ProgressPage
	Pages[2] = StaffPage
	Pages[3] = VipPage
	Pages[4] = Theme1Page
	Pages[5] = Theme2Page
	Pages[6] = Theme3Page
EndEvent

Event OnConfigInit()
	ModName = "Better Skystone Castle"
EndEvent

Event OnPageReset(String a_page)
	ForgetOptions()
	ShownPage = a_page
	If a_page == ProgressPage
		ShowProgress(BSC_Works.Get())
	ElseIf a_page == StaffPage
		SetCursorFillMode(TOP_TO_BOTTOM)
		StaffBackOption = ListStaff()
	ElseIf a_page == VipPage
		SetCursorFillMode(TOP_TO_BOTTOM)
		ShowBeds(BSC_Works.Get().Vips)
	ElseIf ThemeOfPage(a_page) > 0
		ShowTheme(ThemeOfPage(a_page), a_page)
	Else
		SetCursorFillMode(TOP_TO_BOTTOM)
		AddHeaderOption("Developer")
		AddStatus()
		PreviewOption = AddToggleOption("Fill the Collection Hall", IsPreviewing())
		ShowArmoryPreview()
		ShowLibraryPreview()
		FreeOption = AddToggleOption("Everything is free", BSC_Works.Get().AllFree.GetValueInt() == 1)
		RefreshOption = AddAction("Refresh the decorations")
	EndIf
EndEvent

Event OnOptionHighlight(Int a_option)
	If a_option == StatusOption
		SetInfoText("Large changes start when the menu closes. Messages then say how far they are. Around you, in the castle, the screen may go dark for some seconds: the game goes on, stay where you are.")
	ElseIf a_option == BathOption
		SetInfoText("Ticked: you undress when you step into the bath of the Dining Hall, and dress again when you leave it. Clear it to keep your clothes on. The other people of the castle undress in its baths either way.")
	ElseIf a_option == PreviewOption
		SetInfoText("Shows every piece of every collection and lights the whole Skyshard map, owned or not. You receive nothing, and switching it off brings back your real collection. Applied when the menu closes.")
	ElseIf a_option == ArmoryOption
		SetInfoText("Only to see it full: every place of the unique items shows its piece, owned or not. You receive nothing, and what you placed stays yours. Off brings back your own collection. Applied when the menu closes.")
	ElseIf a_option == LibraryOption
		SetInfoText("Only to see it full: every book of the Great Library stands on its shelf, owned or not. You receive nothing, and what you placed stays yours. Off brings back your own library. Applied when the menu closes.")
	ElseIf a_option == FreeOption
		SetInfoText("Sections, people and decorations cost 0 gold. What you take while it is on stays yours. To own the castle itself, tick it on the page " + ProgressPage + ".")
	ElseIf a_option == RefreshOption
		SetInfoText("Turns every decoration of the themes off and on again once, so that a piece that shows when it should not, or the reverse, catches up. Runs when the menu closes, and is the longest of all.")
	ElseIf a_option == BuildAllOption
		SetInfoText("Builds every section, hires everyone and gives you every element of the three decoration themes, without paying. Applied when the menu closes.")
	ElseIf a_option == StartOverOption
		SetInfoText("Takes back every section, person and decoration, puts the castle back on the first theme and sends the guests away, as in a new game. The gold spent is not refunded. Applied when the menu closes.")
	ElseIf a_option == FollowOption
		SetInfoText("Ticked: the castle shows what you own of this theme, and the showroom offers its elements. Switching is free, and each theme keeps what you own of it. Applied when the menu closes.")
	ElseIf a_option == ThemeOwnAllOption
		SetInfoText("Gives you every element of this theme, without paying. They show while the castle follows it. Applied when the menu closes.")
	ElseIf a_option == CastleOption
		SetInfoText("Ticked: the castle is yours, without paying. You receive its key and its deed, and the sign at the gate disappears. Clear it to put the castle back on sale and hand both back, without a refund. Only at the gate of the castle, where the sign stands.")
	ElseIf a_option == SectionsBackOption || a_option == MerchantsBackOption || a_option == StaffBackOption || a_option == ThemeBackOption
		SetInfoText("Clears this whole list, without a refund, and leaves the others as they are. Applied when the menu closes.")
	ElseIf BedOptions.Find(a_option) >= 0
		SetInfoText("Followers who have a bed in the VIP Quarters. Send them with the power of the same name, or with the register of the room. Select one to end their stay.")
	ElseIf FindPurchase(a_option) as BSC_ThemeElement
		SetInfoText("Ticked: yours. It shows while the castle follows this theme. Clear it to go back on the purchase, without a refund. Applied when the menu closes.")
	ElseIf FindPurchase(a_option) as BSC_Person
		SetInfoText("Ticked: hired. Clear it to end the contract, without a refund. Someone who needs a section comes once it is built: the box stays clear until then, and a second click cancels. Applied when the menu closes.")
	ElseIf FindPurchase(a_option)
		SetInfoText("Ticked: yours. Clear it to go back on the purchase, without a refund. Applied when the menu closes.")
	EndIf
EndEvent

Event OnOptionSelect(Int a_option)
	If a_option == StatusOption
		SetTextOptionValue(StatusOption, StatusText())
	ElseIf a_option == BathOption
		ToggleBath()
	ElseIf a_option == PreviewOption
		SetPreview(!IsPreviewing())
	ElseIf a_option == ArmoryOption
		SetArmoryPreview(!BSC_Uniques.Get().IsOn())
	ElseIf a_option == LibraryOption
		SetLibraryPreview(!BSC_Library.Get().IsOn())
	ElseIf a_option == FreeOption
		SetFree(BSC_Works.Get().AllFree.GetValueInt() != 1)
	ElseIf a_option == BuildAllOption
		SetTextOptionValue(a_option, "One moment...")
		BSC_Works.Get().BuildAll()
		Redraw("Own everything")
	ElseIf a_option == StartOverOption
		If ShowMessage("Take back every section, person and decoration? The gold spent is not refunded.")
			SetTextOptionValue(a_option, "One moment...")
			BSC_Works.Get().StartOver()
			Redraw("Start over")
		EndIf
	ElseIf a_option == CastleOption
		ToggleCastle()
	ElseIf a_option == SectionsBackOption
		TakeBackSections()
	ElseIf a_option == MerchantsBackOption
		TakeBackMerchants()
	ElseIf a_option == StaffBackOption
		TakeBackStaff()
	ElseIf a_option == RefreshOption
		RequestRefresh()
	ElseIf a_option == FollowOption
		Follow()
	ElseIf a_option == ThemeOwnAllOption
		SetThemeOwned(True, "Own the whole theme")
	ElseIf a_option == ThemeBackOption
		If ShowMessage("Take back every element of this theme? The gold spent is not refunded.")
			SetThemeOwned(False, "Take all back")
		EndIf
	ElseIf BedOptions.Find(a_option) >= 0
		EndStay(BedOptions.Find(a_option))
	Else
		TogglePurchase(a_option)
	EndIf
EndEvent

Event OnOptionDefault(Int a_option)
	If a_option == PreviewOption
		SetPreview(False)
	ElseIf a_option == ArmoryOption
		SetArmoryPreview(False)
	ElseIf a_option == LibraryOption
		SetLibraryPreview(False)
	ElseIf a_option == FreeOption
		SetFree(False)
	EndIf
EndEvent

; Updates only run once the game is unpaused, so the menu never waits for hundreds of references.
Event OnUpdate()
	PreviewAsked = False
	; Counted first, so that one sign goes from nothing to everything over all the exhibits.
	Bool[] Changing = new Bool[128]
	Int Steps = 0
	Int Near = 0
	Int Index = Exhibits.GetSize()
	While Index > 0
		Index -= 1
		Int Changes = CountChanges(Exhibits.GetAt(Index))
		If Changes > 0 && Index < Changing.Length
			Changing[Index] = True
			Steps += Changes
			If IsNear(Exhibits.GetAt(Index))
				Near += Changes
			EndIf
		EndIf
	EndWhile

	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Collection Hall", Steps, Near >= Sign.FadesFrom) ; what changes in another room is no reason to darken this one
	EndIf
	RefreshExhibits(Changing, True, Sign)
	If Sign
		Sign.Finish()
	EndIf
	; The others have nothing to show for the wait: they are only read again, to be safe, and that takes seconds.
	RefreshExhibits(Changing, False, None)
EndEvent

; Option numbers depend on the page: the ones of the other page must not answer.
Function ForgetOptions()
	PreviewOption = -1
	FreeOption = -1
	BuildAllOption = -1
	StartOverOption = -1
	CastleOption = -1
	SectionsBackOption = -1
	MerchantsBackOption = -1
	StaffBackOption = -1
	RefreshOption = -1
	FollowOption = -1
	ThemeCountOption = -1
	ThemeOwnAllOption = -1
	ThemeBackOption = -1
	StatusOption = -1
	BathOption = -1
	ArmoryOption = -1
	LibraryOption = -1
	PageTheme = 0
	Listed = new BSC_Purchase[128]
	ListedOptions = new Int[128]
	ListedCount = 0
	BedOptions = new Int[32]
EndFunction

; ---- What waits for the menu to close

Function AddStatus()
	StatusOption = AddTextOption("Changes", StatusText())
EndFunction

String Function StatusText()
	If IsWaiting()
		Return "When the menu closes"
	EndIf
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign && Sign.Percent() >= 0
		Return "Under way: " + Sign.Percent() + "%"
	EndIf
	Return "None"
EndFunction

Bool Function IsWaiting()
	BSC_Uniques Uniques = BSC_Uniques.Get()
	BSC_Library Library = BSC_Library.Get()
	Return PreviewAsked || BSC_Works.Get().IsWaiting() || (Uniques && Uniques.IsWaiting()) || (Library && Library.IsWaiting())
EndFunction

; An option that starts something long: its value says that it waits for the menu to close, once clicked.
Int Function AddAction(String asText)
	String Value = ""
	If asText == LastAction && ShownPage == LastPage && IsWaiting()
		Value = "When the menu closes"
	EndIf
	Return AddTextOption(asText, Value)
EndFunction

; A box has no text of its own: the line of the page says it.
Function TellWaiting()
	If StatusOption >= 0
		SetTextOptionValue(StatusOption, StatusText())
	EndIf
EndFunction

; Draws the page again. asAction is the text of the option that was clicked.
Function Redraw(String asAction)
	Remember(asAction)
	ForcePageReset()
EndFunction

Function Remember(String asAction)
	LastAction = asAction
	LastPage = ShownPage
EndFunction

; ---- Pages

; Left column: what the castle is made of. Right column: how it is decorated.
Function ShowProgress(BSC_Works akWorks)
	SetCursorFillMode(TOP_TO_BOTTOM)
	AddHeaderOption("Castle")
	ShowCastle()
	AddEmptyOption()
	AddHeaderOption("Sections")
	AddPurchases(akWorks.Sections)
	AddElements(BSC_Additions.LaterPurchases(), 0, 128)
	SectionsBackOption = AddAction("Take all sections back")
	AddEmptyOption()
	AddHeaderOption("Merchants")
	AddPurchases(akWorks.Merchants)
	MerchantsBackOption = AddAction("Take all merchants back")

	SetCursorPosition(1)
	AddHeaderOption("Works")
	AddStatus()
	AddEmptyOption()
	ShowThemes()
	AddEmptyOption()
	AddHeaderOption("Everything at once")
	BuildAllOption = AddAction("Own everything")
	StartOverOption = AddAction("Start over")
	AddEmptyOption()
	AddHeaderOption("Deep Armory")
	ShowUniques()
	AddEmptyOption()
	AddHeaderOption("Great Library")
	ShowBooks()
	AddEmptyOption()
	AddHeaderOption("Customs of the castle")
	ShowBath()
EndFunction

; One line per theme: how much of it is owned, and which one the castle follows.
Function ShowThemes()
	AddHeaderOption("Decoration themes")
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If !Themes
		AddTextOption("Not ready yet", "", OPTION_FLAG_DISABLED)
		Return
	EndIf
	Int Active = Themes.ActiveTheme()
	Int Number = 1
	While Number <= Themes.Themes.GetSize()
		BSC_Theme Shown = Themes.ThemeNumber(Number)
		If Shown
			String Value = Shown.OwnedCount() + " of " + Shown.Elements.GetSize()
			If Number == Active
				Value += " (active)"
			EndIf
			AddTextOption(Shown.Title, Value)
		EndIf
		Number += 1
	EndWhile
EndFunction

Int Function ThemeOfPage(String asPage)
	If asPage == Theme1Page
		Return 1
	ElseIf asPage == Theme2Page
		Return 2
	ElseIf asPage == Theme3Page
		Return 3
	EndIf
	Return 0
EndFunction

; Left column: the theme, then the elements that change whole rooms, the ones after the twentieth. Right column: the decorations. A theme without
; the former shares its decorations between the two columns.
Function ShowTheme(Int aiTheme, String asTitle)
	SetCursorFillMode(TOP_TO_BOTTOM)
	AddHeaderOption(asTitle)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	BSC_Theme Shown
	If Themes
		Shown = Themes.ThemeNumber(aiTheme)
	EndIf
	If !Shown
		AddTextOption("Not ready yet", "", OPTION_FLAG_DISABLED)
		Return
	EndIf

	PageTheme = aiTheme
	FollowOption = AddToggleOption("The castle follows this theme", Themes.ActiveTheme() == aiTheme)
	ThemeCountOption = AddTextOption("Elements owned", CountText(Shown))
	ThemeOwnAllOption = AddAction("Own the whole theme")
	ThemeBackOption = AddAction("Take all back")
	AddStatus()
	AddEmptyOption()
	Int Size = Shown.Elements.GetSize()
	Int Decorations = 20
	If Size > Decorations
		AddHeaderOption("Rooms, light and grounds")
		AddElements(Shown.Elements, Decorations, Size)
		SetCursorPosition(1)
		AddHeaderOption("Decorations")
		AddElements(Shown.Elements, 0, Decorations)
	Else
		AddHeaderOption("Decorations")
		AddElements(Shown.Elements, 0, Size / 2)
		SetCursorPosition(1)
		AddHeaderOption("More decorations")
		AddElements(Shown.Elements, Size / 2, Size)
	EndIf
EndFunction

String Function CountText(BSC_Theme akTheme)
	Return akTheme.OwnedCount() + " / " + akTheme.Elements.GetSize()
EndFunction

; A FormList cannot become a BSC_Purchase[]: its elements are listed one by one. None lists nothing.
Function AddElements(FormList akElements, Int aiFirst, Int aiEnd)
	If !akElements
		Return
	EndIf
	Int Index = aiFirst
	While Index < aiEnd && Index < akElements.GetSize()
		AddPurchase(akElements.GetAt(Index) as BSC_Purchase)
		Index += 1
	EndWhile
EndFunction

Function Follow()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes && Themes.Pick(PageTheme)
		BSC_Works.Get().ApplySoon()
		TellWaiting()
	EndIf
	SetToggleOptionValue(FollowOption, True)
EndFunction

Function SetThemeOwned(Bool abOwned, String asAction)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.SetOwned(PageTheme, abOwned)
		BSC_Works.Get().ApplySoon()
		Redraw(asAction)
	EndIf
EndFunction

Function RequestRefresh()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.RequestRefresh()
		BSC_Works.Get().ApplySoon()
		Remember("Refresh the decorations")
		SetTextOptionValue(RefreshOption, "When the menu closes")
		TellWaiting()
	EndIf
EndFunction

Function ShowCastle()
	Int Flags = 0
	If !BSC_Castle.FindSign()
		Flags = OPTION_FLAG_DISABLED
	EndIf
	CastleOption = AddToggleOption("Skystone Castle", BSC_Castle.IsOwned(), Flags)
EndFunction

; The switch came with a later version than the castle: greyed out while the plugin does not have it.
Function ShowBath()
	GlobalVariable Undress = BSC_Additions.BathUndress()
	If Undress
		BathOption = AddToggleOption("Undress in the baths", Undress.GetValueInt() == 1)
	Else
		AddTextOption("Undress in the baths", "Not ready yet", OPTION_FLAG_DISABLED)
	EndIf
EndFunction

Function ToggleBath()
	GlobalVariable Undress = BSC_Additions.BathUndress()
	If Undress
		Bool Undresses = Undress.GetValueInt() != 1
		Undress.SetValueInt(Undresses as Int)
		SetToggleOptionValue(BathOption, Undresses)
	EndIf
EndFunction

; A save made before the service at the tables keeps the staff it had then: the waitress is only known to the service.
Int Function ListStaff()
	AddStatus()
	AddHeaderOption("People for hire")
	AddPurchases(BSC_Works.Get().Household.Staff)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		AddPurchases(Service.Staff)
	EndIf
	Return AddAction("Take all back")
EndFunction

Function AddPurchases(BSC_Purchase[] akPurchases)
	Int Index = 0
	While Index < akPurchases.Length
		AddPurchase(akPurchases[Index])
		Index += 1
	EndWhile
EndFunction

; Each purchase once: the server is in both lists.
Function AddPurchase(BSC_Purchase akPurchase)
	If akPurchase && Listed.Find(akPurchase) < 0 && ListedCount < Listed.Length
		Listed[ListedCount] = akPurchase
		ListedOptions[ListedCount] = AddToggleOption(akPurchase.GetTitle(), akPurchase.IsOwned())
		ListedCount += 1
	EndIf
EndFunction

Function ShowBeds(BSC_VipQuarters akVips)
	AddHeaderOption("Beds")
	Int Bed = 0
	While Bed < akVips.Spots.Length
		Actor Who = akVips.FindOwner(Bed)
		If Who
			BedOptions[Bed] = AddTextOption("Bed " + (Bed + 1), Who.GetDisplayName())
		Else
			BedOptions[Bed] = AddTextOption("Bed " + (Bed + 1), "Free", OPTION_FLAG_DISABLED)
		EndIf
		Bed += 1
	EndWhile
EndFunction

Function EndStay(Int aiBed)
	BSC_VipQuarters Vips = BSC_Works.Get().Vips
	Actor Who = Vips.FindOwner(aiBed)
	If Who && ShowMessage("End the stay of " + Who.GetDisplayName() + "?")
		Vips.Release(aiBed)
		ForcePageReset()
	EndIf
EndFunction

BSC_Purchase Function FindPurchase(Int aiOption)
	Int Index = ListedOptions.Find(aiOption)
	If Index < 0 || Index >= ListedCount
		Return None
	EndIf
	Return Listed[Index]
EndFunction

Function TogglePurchase(Int aiOption)
	BSC_Purchase Purchase = FindPurchase(aiOption)
	If !Purchase
		Return
	EndIf

	BSC_Works.Get().Household.Settle()
	Purchase.Toggle()
	SetToggleOptionValue(aiOption, Purchase.IsOwned())
	If ThemeCountOption >= 0
		BSC_Theme Shown = BSC_DecorThemes.Get().ThemeNumber(PageTheme)
		SetTextOptionValue(ThemeCountOption, CountText(Shown))
	EndIf
	BSC_Works.Get().ApplySoon()
	TellWaiting()
EndFunction

; Same as the page: the sections that the quest lists, and the later ones.
Function TakeBackSections()
	If ShowMessage("Take back every section? The gold spent is not refunded.")
		BSC_Works Works = BSC_Works.Get()
		Works.SetSectionsOwned(False)
		Works.ApplySoon()
		Redraw("Take all sections back")
	EndIf
EndFunction

Function TakeBackMerchants()
	If ShowMessage("Take back every merchant? The gold spent is not refunded.")
		BSC_Works Works = BSC_Works.Get()
		Works.SetOwned(Works.Merchants, False)
		Works.ApplySoon()
		Redraw("Take all merchants back")
	EndIf
EndFunction

; Same as the page: the people of the household, and those only the service at the tables knows.
Function TakeBackStaff()
	If ShowMessage("Take back every contract? The gold spent is not refunded.")
		BSC_Works Works = BSC_Works.Get()
		Works.SetOwned(Works.Household.Staff, False)
		BSC_TableService Service = BSC_TableService.Get()
		If Service
			Works.SetOwned(Service.Staff, False)
		EndIf
		Works.ApplySoon()
		Redraw("Take all back")
	EndIf
EndFunction

; The sign may still show its former state while the menu is open: the option shows what was asked for.
Function ToggleCastle()
	ObjectReference Sign = BSC_Castle.FindSign()
	If Sign
		Bool Owned = !BSC_Castle.IsOwned()
		BSC_Castle.SetOwned(Sign, Owned)
		SetToggleOptionValue(CastleOption, Owned)
	EndIf
EndFunction

Function SetFree(Bool abFree)
	BSC_Works.Get().AllFree.SetValueInt(abFree as Int)
	SetToggleOptionValue(FreeOption, abFree)
EndFunction

Bool Function IsPreviewing()
	Return PreviewAll.GetValueInt() == 1
EndFunction

Function SetPreview(Bool abPreview)
	PreviewAll.SetValueInt(abPreview as Int)
	SetToggleOptionValue(PreviewOption, abPreview)
	PreviewAsked = True
	RegisterForSingleUpdate(0.1)
	TellWaiting()
EndFunction

; How far the collection of the Deep Armory is.
Function ShowUniques()
	BSC_Uniques Uniques = BSC_Uniques.Get()
	If Uniques && Uniques.IsBuilt()
		AddTextOption("Unique items on display", Uniques.CountHeld() + " of " + Uniques.CountTotal())
	Else
		AddTextOption("Unique items on display", "Build it first", OPTION_FLAG_DISABLED)
	EndIf
EndFunction

; Greyed out while there is no room to fill. It can always be switched off.
Function ShowArmoryPreview()
	BSC_Uniques Uniques = BSC_Uniques.Get()
	If !Uniques
		AddTextOption("Fill the Deep Armory", "Not ready yet", OPTION_FLAG_DISABLED)
	ElseIf Uniques.IsOn() || Uniques.IsBuilt()
		ArmoryOption = AddToggleOption("Fill the Deep Armory", Uniques.IsOn())
	Else
		AddTextOption("Fill the Deep Armory", "Build it first", OPTION_FLAG_DISABLED)
	EndIf
EndFunction

Function SetArmoryPreview(Bool abShown)
	BSC_Uniques.Get().Ask(abShown)
	SetToggleOptionValue(ArmoryOption, abShown)
	TellWaiting()
EndFunction

; How full the Great Library is.
Function ShowBooks()
	BSC_Library Library = BSC_Library.Get()
	If Library && Library.IsBuilt()
		AddTextOption("Books on their shelves", Library.CountHeld() + " of " + Library.CountTotal())
	Else
		AddTextOption("Books on their shelves", "Build it first", OPTION_FLAG_DISABLED)
	EndIf
EndFunction

; As ShowArmoryPreview.
Function ShowLibraryPreview()
	BSC_Library Library = BSC_Library.Get()
	If !Library
		AddTextOption("Fill the Great Library", "Not ready yet", OPTION_FLAG_DISABLED)
	ElseIf Library.IsOn() || Library.IsBuilt()
		LibraryOption = AddToggleOption("Fill the Great Library", Library.IsOn())
	Else
		AddTextOption("Fill the Great Library", "Build it first", OPTION_FLAG_DISABLED)
	EndIf
EndFunction

Function SetLibraryPreview(Bool abShown)
	BSC_Library.Get().Ask(abShown)
	SetToggleOptionValue(LibraryOption, abShown)
	TellWaiting()
EndFunction

; The entry of an uninstalled patch is None: every cast fails and it is skipped.
Int Function CountChanges(Form akExhibit)
	BSC_CollectionVault Vault = akExhibit as BSC_CollectionVault
	If Vault
		Return Vault.CountChanges()
	EndIf
	Return CountCrystals(akExhibit as BSC_SkyshardMap)
EndFunction

; The preview only shows or hides the crystals not absorbed yet.
Int Function CountCrystals(BSC_SkyshardMap akMap)
	If !akMap
		Return 0
	EndIf
	Int Missing = akMap.Lights.GetSize() - akMap.AbsorbedShards.GetSize()
	If Missing < 0
		Return 0
	EndIf
	Return Missing
EndFunction

Bool Function IsNear(Form akExhibit)
	ObjectReference Exhibit = akExhibit as ObjectReference
	Return Exhibit && Exhibit.Is3DLoaded()
EndFunction

Function RefreshExhibits(Bool[] akChanging, Bool abChanging, BSC_Progress akSign)
	Int Index = Exhibits.GetSize()
	While Index > 0
		Index -= 1
		If (Index < akChanging.Length && akChanging[Index]) == abChanging
			RefreshExhibit(Exhibits.GetAt(Index), akSign)
		EndIf
	EndWhile
EndFunction

; akSign is open, or None.
Function RefreshExhibit(Form akExhibit, BSC_Progress akSign)
	BSC_CollectionVault Vault = akExhibit as BSC_CollectionVault
	If Vault
		Vault.RefreshFor(akSign)
		Return
	EndIf

	BSC_SkyshardMap ShardMap = akExhibit as BSC_SkyshardMap
	If ShardMap
		ShardMap.Refresh()
		If akSign
			akSign.Step(CountCrystals(ShardMap))
		EndIf
	EndIf
EndFunction
