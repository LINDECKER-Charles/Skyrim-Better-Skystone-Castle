ScriptName BSC_CollectionMaster Extends ObjectReference
{Register at the entrance of the Collection Hall, for the whole room: places everything that the player carries, whatever the collection. The register of each collection stays.
A chest of another mod's patch is only known while that patch is installed. Another room extends this script with its own chests.}

Message Property Menu Auto
{Buttons, in order: place everything, how far each collection is, show or hide the missing pieces, leave. No number in its text: nothing is counted before it opens.}
Message Property NothingMessage Auto
Message Property BusyMessage Auto

; None of these relies on an initial value.
; One piece of work at a time. A save made in the middle of it may never give the end back: it only holds for the load of the game that it began in.
Bool Working
Int WorkingSession
Int Turn
; What the last sweep did, all chests together.
Int Stored
Int ForQuests
Int InUse
Int Over

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef != Player
		Return
	EndIf
	Int Now = BSC_Library.Session()
	If Working && WorkingSession == Now
		BusyMessage.Show()
		Return
	EndIf
	Working = True
	WorkingSession = Now
	Turn += 1
	Int Mine = Turn
	Open(Player)
	If Mine == Turn
		Working = False
	EndIf
EndEvent

Function Open(Actor akPlayer)
	Form[] All = Chests()
	If HasNone(All)
		Debug.MessageBox(WhyEmpty())
		Return
	EndIf
	Int Choice = Menu.Show()
	If Choice == 0
		PlaceAll(akPlayer, All)
	ElseIf Choice == 1
		Debug.MessageBox(HowFar(All))
	ElseIf Choice == 2
		ToggleAll(All)
	EndIf
EndFunction

; ---- What each room answers for itself

; The chests of the room, None for one that is not there. By the same number as Titles.
Form[] Function Chests()
	BSC_Works Works = BSC_Works.Get()
	If Works && Works.KnowsPatches()
		Return Works.KnownPatches()
	EndIf
	Return BSC_Tally.FindPatches(BSC_Tally.FindInstalled()) ; the first seconds after a load
EndFunction

String[] Function Titles()
	Return BSC_Tally.CollectionTitles()
EndFunction

String Function Room()
	Return "Collection Hall"
EndFunction

; For BSC_SortShow.
Int Function Place()
	Return BSC_SortShow.CollectionHall()
EndFunction

; The option of the menu that fills the room, which the register switches off too: otherwise nothing would hide.
Bool Function IsPreviewing()
	Return BSC_Hall.IsPreviewing()
EndFunction

Function EndPreview()
	(Game.GetFormFromFile(0x000862, BSC_Hall.PluginName()) as GlobalVariable).SetValueInt(0) ; BSC_PreviewAll
	BSC_SkyshardMap Map = Chests()[BSC_Tally.MapRank()] as BSC_SkyshardMap
	If Map
		Map.Refresh()
	EndIf
EndFunction

; How many things the player carries that have a place here, copies included.
Int Function CountCarried(Actor akPlayer, Form[] akChests)
	Int Sum = 0
	Int Index = akChests.Length
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault
			Sum += akPlayer.GetItemCount(Vault.Items)
		EndIf
	EndWhile
	Return Sum
EndFunction

; Whether a chest has anything to look for.
Bool Function Concerns(Actor akPlayer, BSC_CollectionVault akVault)
	Return akPlayer.GetItemCount(akVault.Items) > 0
EndFunction

; What each chest will look through.
Form[] Function Carried(Actor akPlayer)
	Return akPlayer.GetContainerForms()
EndFunction

; ---- Placing

; The inventory is read once for all the chests. Each thing goes straight from the player into a chest: whatever stops the work, the rest stays with him.
Function PlaceAll(Actor akPlayer, Form[] akChests)
	Int Waiting = CountCarried(akPlayer, akChests)
	If Waiting == 0
		NothingMessage.Show()
		Return
	EndIf
	BSC_SortShow.Play(Place())
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin(Room(), Waiting, False)
	EndIf
	String Placed = Sweep(akPlayer, akChests, Sign)
	If Sign
		Sign.Finish()
	EndIf
	BSC_SortShow.End(Place())
	Debug.MessageBox(Report(Placed))
EndFunction

; Answers one line for each collection that received something.
String Function Sweep(Actor akPlayer, Form[] akChests, BSC_Progress akSign)
	Stored = 0
	ForQuests = 0
	InUse = 0
	Over = 0
	Form[] Things = Carried(akPlayer)
	Form[] Needed = BSC_QuestItems.HeldBy(akPlayer)
	String[] Names = Titles()
	String Lines = ""
	Int Index = 0
	While Index < akChests.Length
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault && Concerns(akPlayer, Vault)
			If Stored + ForQuests + InUse + Over > 0
				BSC_SortShow.Play(Place()) ; each chest counts from there how long the show still lasts
			EndIf
			Int Added = Vault.StoreAmong(Things, akPlayer, Needed, akSign)
			If Added > 0
				Lines += "\n" + Names[Index] + ": " + Added
			EndIf
			Stored += Added
			ForQuests += Vault.LeftForQuests
			InUse += Vault.LeftInUse
			Over += Vault.LeftOver
		EndIf
		Index += 1
	EndWhile
	Return Lines
EndFunction

String Function Report(String asPlaced)
	String Text = "Nothing new to place."
	If Stored == 1
		Text = "1 new piece is on display."
	ElseIf Stored > 1
		Text = Stored + " new pieces are on display."
	EndIf
	If asPlaced != ""
		Text += "\n" + asPlaced
	EndIf
	If ForQuests + InUse + Over > 0
		Text += "\n\nStill with me:"
	EndIf
	If ForQuests > 0
		Text += "\n" + ForQuests + " that a quest needs"
	EndIf
	If InUse > 0
		Text += "\n" + InUse + " worn or marked as favorites"
	EndIf
	If Over > 0
		Text += "\n" + Over + " already on display here"
	EndIf
	Return Text
EndFunction

; ---- How far the room is

String Function HowFar(Form[] akChests)
	String[] Names = Titles()
	String Lines = ""
	Int Held = 0
	Int Total = 0
	Int Index = 0
	While Index < akChests.Length
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault
			; Each count asked once: the register answers within a third of a second with every collection.
			Int Shown = Vault.KnownHeld()
			If Shown < 0
				Vault.ReadChest() ; the first seconds after a load
				Shown = Vault.KnownHeld()
			EndIf
			Int Pieces = Vault.KnownTotal()
			Lines += "\n" + Names[Index] + ": " + Shown + " of " + Pieces
			Held += Shown
			Total += Pieces
		EndIf
		Index += 1
	EndWhile
	Return Room() + ": " + Held + " of " + Total + " pieces on display.\n" + Lines
EndFunction

; ---- The missing pieces

; All the chests follow one answer, whatever the register of each one was last asked: once everything shows, the next time hides what is missing.
Function ToggleAll(Form[] akChests)
	Bool Shown = !ShowsAll(akChests)
	If !Shown && IsPreviewing()
		EndPreview()
	EndIf
	Int Steps = 0
	Bool Near = False
	Int Index = akChests.Length
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault
			Vault.ShowMissing(Shown)
			Steps += Vault.CountChanges()
			Near = Near || Vault.Is3DLoaded()
		EndIf
	EndWhile

	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin(Room(), Steps, Near)
	EndIf
	Index = akChests.Length
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault
			Vault.RefreshFor(Sign)
		EndIf
	EndWhile
	If Sign
		Sign.Finish()
	EndIf
EndFunction

Bool Function ShowsAll(Form[] akChests)
	If IsPreviewing()
		Return True
	EndIf
	Int Index = akChests.Length
	While Index > 0
		Index -= 1
		BSC_CollectionVault Vault = akChests[Index] as BSC_CollectionVault
		If Vault && !Vault.IsShowingMissing()
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; ---- Without any collection

Bool Function HasNone(Form[] akChests)
	Int Index = akChests.Length
	While Index > 0
		Index -= 1
		If akChests[Index] as BSC_CollectionVault
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

String Function WhyEmpty()
	String[] Names = Titles()
	String Text = "This hall is ready, but its shelves are still waiting. Each collection comes from another mod:\n"
	Int Index = 0
	While Index < Names.Length
		If Index != BSC_Tally.MapRank()
			Text += "\n" + Names[Index]
		EndIf
		Index += 1
	EndWhile
	Return Text + "\n\nInstall the ones you like, then add their patches with the installer of Better Skystone Castle. The rest of the hall fills up by itself."
EndFunction
