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

Int PreviewOption = -1
Int FreeOption = -1
Int BuildAllOption = -1
Int StartOverOption = -1
Int CastleOption = -1
Int SectionsBackOption = -1
Int MerchantsBackOption = -1
Int DecorsBackOption = -1
Int StaffBackOption = -1

; Purchases on the page, and the option of each.
BSC_Purchase[] Listed
Int[] ListedOptions
Int ListedCount
; Option of each bed of the VIP Quarters.
Int[] BedOptions

; The menu of a save made before the pages existed is updated too: SkyUI calls OnVersionUpdate for both.
Int Function GetVersion()
	Return 4
EndFunction

Event OnVersionUpdate(Int a_version)
	Pages = new String[4]
	Pages[0] = "Developer"
	Pages[1] = ProgressPage
	Pages[2] = StaffPage
	Pages[3] = VipPage
EndEvent

Event OnConfigInit()
	ModName = "Better Skystone Castle"
EndEvent

Event OnPageReset(String a_page)
	ForgetOptions()
	If a_page == ProgressPage
		ShowProgress(BSC_Works.Get())
	ElseIf a_page == StaffPage
		SetCursorFillMode(TOP_TO_BOTTOM)
		StaffBackOption = ListStaff()
	ElseIf a_page == VipPage
		SetCursorFillMode(TOP_TO_BOTTOM)
		ShowBeds(BSC_Works.Get().Vips)
	Else
		AddHeaderOption("Developer")
		AddEmptyOption()
		PreviewOption = AddToggleOption("Fill the Collection Hall", IsPreviewing())
		FreeOption = AddToggleOption("Everything is free", BSC_Works.Get().AllFree.GetValueInt() == 1)
	EndIf
EndEvent

Event OnOptionHighlight(Int a_option)
	If a_option == PreviewOption
		SetInfoText("Shows every piece of every collection and lights the whole Skyshard map, owned or not. You receive nothing, and switching it off brings back your real collection. Applied when the menu closes.")
	ElseIf a_option == FreeOption
		SetInfoText("Sections, people and decorations cost 0 gold. What you take while it is on stays yours. To own the castle itself, tick it on the page " + ProgressPage + ".")
	ElseIf a_option == BuildAllOption
		SetInfoText("Builds every section, hires everyone and unlocks every decoration, without paying.")
	ElseIf a_option == StartOverOption
		SetInfoText("Takes back every section, person and decoration, and sends the guests away, as in a new game. The gold spent is not refunded.")
	ElseIf a_option == CastleOption
		SetInfoText("Ticked: the castle is yours, without paying. You receive its key and its deed, and the sign at the gate disappears. Clear it to put the castle back on sale and hand both back, without a refund. Only at the gate of the castle, where the sign stands.")
	ElseIf a_option == SectionsBackOption || a_option == MerchantsBackOption || a_option == DecorsBackOption || a_option == StaffBackOption
		SetInfoText("Clears this whole list, without a refund, and leaves the others as they are. Applied when the menu closes.")
	ElseIf BedOptions.Find(a_option) >= 0
		SetInfoText("Followers who have a bed in the VIP Quarters. Send them with the power of the same name, or with the register of the room. Select one to end their stay.")
	ElseIf FindPurchase(a_option) as BSC_Person
		SetInfoText("Ticked: hired. Clear it to end the contract, without a refund. Someone who needs a section comes once it is built: the box stays clear until then, and a second click cancels. Applied when the menu closes.")
	ElseIf FindPurchase(a_option)
		SetInfoText("Ticked: yours. Clear it to go back on the purchase, without a refund. Applied when the menu closes.")
	EndIf
EndEvent

Event OnOptionSelect(Int a_option)
	If a_option == PreviewOption
		SetPreview(!IsPreviewing())
	ElseIf a_option == FreeOption
		SetFree(BSC_Works.Get().AllFree.GetValueInt() != 1)
	ElseIf a_option == BuildAllOption
		BSC_Works.Get().BuildAll()
		ForcePageReset()
	ElseIf a_option == StartOverOption
		If ShowMessage("Take back every section, person and decoration? The gold spent is not refunded.")
			BSC_Works.Get().StartOver()
			ForcePageReset()
		EndIf
	ElseIf a_option == CastleOption
		ToggleCastle()
	ElseIf a_option == SectionsBackOption
		TakeBack("section", BSC_Works.Get().Sections)
	ElseIf a_option == MerchantsBackOption
		TakeBack("merchant", BSC_Works.Get().Merchants)
	ElseIf a_option == DecorsBackOption
		TakeBack("decoration", BSC_Works.Get().Decors)
	ElseIf a_option == StaffBackOption
		TakeBackStaff()
	ElseIf BedOptions.Find(a_option) >= 0
		EndStay(BedOptions.Find(a_option))
	Else
		TogglePurchase(a_option)
	EndIf
EndEvent

Event OnOptionDefault(Int a_option)
	If a_option == PreviewOption
		SetPreview(False)
	ElseIf a_option == FreeOption
		SetFree(False)
	EndIf
EndEvent

; Updates only run once the game is unpaused, so the menu never waits for hundreds of references.
Event OnUpdate()
	Int Index = Exhibits.GetSize()
	While Index > 0
		Index -= 1
		RefreshExhibit(Exhibits.GetAt(Index))
	EndWhile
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
	DecorsBackOption = -1
	StaffBackOption = -1
	Listed = new BSC_Purchase[128]
	ListedOptions = new Int[128]
	ListedCount = 0
	BedOptions = new Int[32]
EndFunction

; Left column: what the castle is made of. Right column: how the hall is decorated.
Function ShowProgress(BSC_Works akWorks)
	SetCursorFillMode(TOP_TO_BOTTOM)
	AddHeaderOption("Castle")
	ShowCastle()
	AddEmptyOption()
	SectionsBackOption = List("Sections", akWorks.Sections)
	AddEmptyOption()
	MerchantsBackOption = List("Merchants", akWorks.Merchants)

	SetCursorPosition(1)
	DecorsBackOption = List("Decorations", akWorks.Decors)
	AddEmptyOption()
	AddHeaderOption("Everything at once")
	BuildAllOption = AddTextOption("Own everything", "")
	StartOverOption = AddTextOption("Start over", "")
EndFunction

Function ShowCastle()
	Int Flags = 0
	If !BSC_Castle.FindSign()
		Flags = OPTION_FLAG_DISABLED
	EndIf
	CastleOption = AddToggleOption("Skystone Castle", BSC_Castle.IsOwned(), Flags)
EndFunction

; Returns the option that takes the whole list back.
Int Function List(String asHeader, BSC_Purchase[] akPurchases)
	AddHeaderOption(asHeader)
	AddPurchases(akPurchases)
	Return AddTextOption("Take all back", "")
EndFunction

; A save made before the service at the tables keeps the staff it had then: the waitress is only known to the service.
Int Function ListStaff()
	AddHeaderOption("People for hire")
	AddPurchases(BSC_Works.Get().Household.Staff)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		AddPurchases(Service.Staff)
	EndIf
	Return AddTextOption("Take all back", "")
EndFunction

; Each purchase once: the server is in both lists.
Function AddPurchases(BSC_Purchase[] akPurchases)
	Int Index = 0
	While Index < akPurchases.Length
		If Listed.Find(akPurchases[Index]) < 0
			Listed[ListedCount] = akPurchases[Index]
			ListedOptions[ListedCount] = AddToggleOption(akPurchases[Index].Title, akPurchases[Index].IsOwned())
			ListedCount += 1
		EndIf
		Index += 1
	EndWhile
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
	BSC_Works.Get().ApplySoon()
EndFunction

Function TakeBack(String asKind, BSC_Purchase[] akPurchases)
	If ShowMessage("Take back every " + asKind + "? The gold spent is not refunded.")
		BSC_Works Works = BSC_Works.Get()
		Works.SetOwned(akPurchases, False)
		Works.ApplySoon()
		ForcePageReset()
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
		ForcePageReset()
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
	RegisterForSingleUpdate(0.1)
EndFunction

; The entry of an uninstalled patch is None: both casts fail and it is skipped.
Function RefreshExhibit(Form akExhibit)
	BSC_CollectionVault Vault = akExhibit as BSC_CollectionVault
	If Vault
		Vault.Refresh()
		Return
	EndIf

	BSC_SkyshardMap ShardMap = akExhibit as BSC_SkyshardMap
	If ShardMap
		ShardMap.Refresh()
	EndIf
EndFunction
