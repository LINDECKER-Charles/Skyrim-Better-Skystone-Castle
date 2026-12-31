ScriptName BSC_Works Extends Quest
{Progress of the castle: everything that can be bought, and the state that follows from it.}

BSC_Purchase[] Property Sections Auto
BSC_Purchase[] Property Merchants Auto
{As a save holds it: those hired since are in BSC_Additions.LaterMerchants.}
BSC_Household Property Household Auto
{Everyone who can be hired or invited.}
BSC_VipQuarters Property Vips Auto
{The followers who have a bed in the castle.}
ObjectReference Property FormerSwitch Auto
{Enable parent of the people of the castle before they were for hire. Its horse still follows it.}
GlobalVariable Property AllFree Auto

; BSC_WorksQuest
BSC_Works Function Get() Global
	Return Game.GetFormFromFile(0x02033E, BSC_Hall.PluginName()) as BSC_Works
EndFunction

; None of these relies on an initial value: a save made before they existed starts them all at 0 or False.
Bool Busy
Bool Again
Bool Everything ; the next pass applies every purchase, not only the ones that do not look as they should
Bool Asked      ; the player waits for the next pass: it says how far it is

; Number of times a game was loaded: what a script remembers of the state of a room only holds within one of them.
Int Property Session = 0 Auto Hidden

; What the patches of the other mods add, as BSC_Tally.FindPatches answers: looked for once each time a game is loaded, since asking for a plugin takes a frame.
Form[] Patches
Int PatchesSession

; Goes up each time a purchase is written, so that a count of them only starts again after one.
Int Property Purchased Auto Hidden
; What CountPurchases answers, and Purchased at that time.
Int[] Bought
Int BoughtAt

; False while they have not been looked for since the game was loaded. The list of a save made with an older version may be shorter: it is not known either.
Bool Function KnowsPatches()
	Return PatchesSession == Session && Patches && Patches.Length == BSC_Tally.Ranks()
EndFunction

; Nothing in any place until KnowsPatches: a list, never None. The compiler turns a None written where a list goes into a cast that the game refuses.
Form[] Function KnownPatches()
	If KnowsPatches()
		Return Patches
	EndIf
	Return new Form[11]
EndFunction

Function KeepPatches(Form[] akPatches)
	Patches = akPatches
	PatchesSession = Session
	BoughtAt = -1 ; a new version may have more to sell
EndFunction

; What the player owns, then what there is: the sections, the merchants, then the people for hire.
Int[] Function CountPurchases()
	Int Now = Purchased
	If Bought && BoughtAt == Now
		Return Bought
	EndIf
	Int[] Sums = new Int[6]
	BSC_Tally.JoinOwned(Sums, 0, Sections)
	BSC_Tally.JoinListed(Sums, 0, BSC_Additions.LaterPurchases())
	BSC_Tally.JoinOwned(Sums, 2, Merchants)
	BSC_Tally.JoinListed(Sums, 2, BSC_Additions.LaterMerchants())
	BSC_Tally.JoinOwned(Sums, 4, Household.Staff)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		BSC_Tally.JoinOthers(Sums, 4, Service.Staff, Household.Staff)
	EndIf
	Bought = Sums
	BoughtAt = Now
	Return Sums
EndFunction

; References of a plugin that has just been added to a save may not have their scripts yet: the first pass waits.
Event OnInit()
	Everything = True
	RegisterForSingleUpdate(1.0)
EndEvent

; The first one comes a second after a game is loaded, or after the mod is added to a save: the followers around the player are there to come along.
Event OnUpdate()
	BSC_Hall.LeaveObservatory()
	; Only here, when a game is loaded: nobody is thrown out of the hall while they come in through a door.
	BSC_Hall.BringPlayerBack()
	Bool Whole = Everything
	If Whole
		AwaitAdditions()
	EndIf
	Apply()
	If Whole
		BSC_Tally.ReadAll() ; last: only the menu waits for it
	Else
		BSC_Tally.CountOwned()
	EndIf
EndEvent

; After a purchase, or a change in the cabinets of the library, so that the menu finds the counts ready. In game time: OnUpdate belongs to the passes.
Function CountSoon()
	RegisterForSingleUpdateGameTime(0.005) ; about a second
EndFunction

Event OnUpdateGameTime()
	BSC_Tally.CountOwned()
	BSC_Library Library = BSC_Library.Get()
	If Library && !BSC_Tally.IsKnown(Library.KnownPapers())
		Library.CountPapers()
	EndIf
EndEvent

; What a new version adds may get its script a moment after the load. A purchase without one is left out of the pass, and its door would stay open until the
; next.
Function AwaitAdditions()
	AwaitList(BSC_Additions.LaterMerchants(), AwaitList(BSC_Additions.LaterPurchases(), 50))
EndFunction

; Returns the tries left to the next list.
Int Function AwaitList(FormList akLater, Int aiTries)
	If !akLater
		Return aiTries
	EndIf
	Int Index = 0
	While Index < akLater.GetSize() && aiTries > 0
		If akLater.GetAt(Index) as BSC_Purchase
			Index += 1
		Else
			aiTries -= 1
			Utility.Wait(0.1)
		EndIf
	EndWhile
	Return aiTries
EndFunction

; For what the player asked. Updates only run once the game is unpaused, so a menu never waits for the whole castle.
Function ApplySoon(Float afDelay = 0.1)
	Asked = True
	RegisterForSingleUpdate(afDelay)
EndFunction

; What was asked waits for the menu to close.
Bool Function IsWaiting()
	Return Asked
EndFunction

; Asked when a game is loaded. A save made in the middle of Apply may come back without its running call: Busy would then stay set for good.
Function Loaded()
	Busy = False
	Again = False
	Everything = True
	Session += 1
	BoughtAt = -1 ; what an earlier version counted may be wrong
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.Loaded()
	EndIf
	RegisterForSingleUpdate(1.0)
EndFunction

; One pass at a time: a request that comes during a pass is taken by that pass, which goes round again.
Function Apply()
	Again = True
	If Busy
		Return
	EndIf
	Busy = True
	While Again
		Again = False
		Bool Full = Everything
		Bool Signed = Asked
		Everything = False
		Asked = False
		Pass(Full, Signed)
	EndWhile
	Busy = False
EndFunction

; abFull also repairs what no purchase looks at, such as the packages of the people.
Function Pass(Bool abFull, Bool abSigned)
	BSC_Purchase[] Waiting = new BSC_Purchase[128]
	Int Count = CollectAll(Waiting, abFull)
	BSC_Progress Sign
	If abSigned
		Sign = BSC_Progress.Get()
	EndIf
	; Open around everything: the themes count their own steps in the same sign, and darken the screen when they have much to change.
	If Sign
		Sign.Begin("Works in the castle", Count, False)
	EndIf

	; First, because it is what the player looks at. The decoration themes have their own controller: a save made before it existed finds it by FormID.
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.Apply()
		; The menu gives and takes back elements too: the glass of the stands follows.
		BSC_Showroom.Changed()
	EndIf
	StartQuests()
	Int Index = 0
	While Index < Count
		Waiting[Index].Apply()
		If Sign
			Sign.Step()
		EndIf
		Index += 1
	EndWhile
	ApplyRooms(abFull)
	BringBackHorse()

	If Sign
		Sign.Finish()
	EndIf
EndFunction

; A quest that starts with the game does not always start in a save made before it existed.
Function StartQuests()
	If !Household.IsRunning()
		Household.Start()
	EndIf
	BSC_TableService Service = BSC_TableService.Get()
	If Service && !Service.IsRunning()
		Service.Start()
	EndIf
	; Undresses the player in the bath, and frees whoever left one without their clothes.
	BSC_Bather.Wake()
EndFunction

; Every purchase but the elements of the themes. Returns how many there are to apply.
Int Function CollectAll(BSC_Purchase[] akWaiting, Bool abFull)
	Int Count = Collect(Sections, akWaiting, 0, abFull)
	Count = CollectListed(BSC_Additions.LaterPurchases(), akWaiting, Count, abFull)
	Count = Collect(Merchants, akWaiting, Count, abFull)
	Count = CollectListed(BSC_Additions.LaterMerchants(), akWaiting, Count, abFull)
	Count = Collect(Household.Staff, akWaiting, Count, abFull)
	; The household of a save made before the table service does not list its new waitress.
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		Count = Collect(Service.Staff, akWaiting, Count, abFull)
	EndIf
	Return Count
EndFunction

Int Function Collect(BSC_Purchase[] akPurchases, BSC_Purchase[] akWaiting, Int aiCount, Bool abFull)
	Int Index = 0
	While Index < akPurchases.Length
		aiCount = Add(akPurchases[Index], akWaiting, aiCount, abFull)
		Index += 1
	EndWhile
	Return aiCount
EndFunction

; A FormList of a later version, None in a plugin that does not have it.
Int Function CollectListed(FormList akPurchases, BSC_Purchase[] akWaiting, Int aiCount, Bool abFull)
	If akPurchases
		Int Index = 0
		While Index < akPurchases.GetSize()
			aiCount = Add(akPurchases.GetAt(Index) as BSC_Purchase, akWaiting, aiCount, abFull)
			Index += 1
		EndWhile
	EndIf
	Return aiCount
EndFunction

; Whether it is up to date is read from the castle itself, never remembered: a purchase is also applied from its boards or its contract, without
; going through here.
Int Function Add(BSC_Purchase akPurchase, BSC_Purchase[] akWaiting, Int aiCount, Bool abFull)
	If !akPurchase || aiCount >= akWaiting.Length || akWaiting.Find(akPurchase) >= 0
		Return aiCount
	ElseIf !abFull && akPurchase.IsUpToDate()
		Return aiCount
	EndIf
	akWaiting[aiCount] = akPurchase
	Return aiCount + 1
EndFunction

; The key of a room hangs while nobody lives there. A guest chosen at the board is already there: only a room emptied from elsewhere waits.
Function ApplyRooms(Bool abFull)
	Int Index = Household.Rooms.Length
	While Index > 0
		Index -= 1
		BSC_GuestRoom Room = Household.Rooms[Index]
		If abFull || Room.HangingKey.IsDisabled() == (Room.Current() < 0)
			Room.Apply()
		EndIf
	EndWhile
EndFunction

; The switch that could turn it off in an earlier save is gone.
Function BringBackHorse()
	If FormerSwitch && FormerSwitch.IsDisabled()
		FormerSwitch.EnableNoWait()
	EndIf
EndFunction

Function BuildAll()
	SetAllOwned(True)
	ApplySoon()
EndFunction

; Reset is already a function of every quest.
Function StartOver()
	SetAllOwned(False)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.StartOver()
	EndIf
	Household.StartOver()
	ApplySoon()
EndFunction

Function SetAllOwned(Bool abOwned)
	SetSectionsOwned(abOwned)
	SetMerchantsOwned(abOwned)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.SetAllOwned(abOwned)
	EndIf
	SetOwned(Household.Staff, abOwned)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		SetOwned(Service.Staff, abOwned)
	EndIf
EndFunction

Function SetSectionsOwned(Bool abOwned)
	SetOwned(Sections, abOwned)
	SetListedOwned(BSC_Additions.LaterPurchases(), abOwned)
EndFunction

Function SetMerchantsOwned(Bool abOwned)
	SetOwned(Merchants, abOwned)
	SetListedOwned(BSC_Additions.LaterMerchants(), abOwned)
EndFunction

Function SetListedOwned(FormList akPurchases, Bool abOwned)
	Int Index = 0
	If akPurchases
		Index = akPurchases.GetSize()
	EndIf
	While Index > 0
		Index -= 1
		SetOneOwned(akPurchases.GetAt(Index) as BSC_Purchase, abOwned)
	EndWhile
EndFunction

Function SetOwned(BSC_Purchase[] akPurchases, Bool abOwned)
	Household.Settle()
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		SetOneOwned(akPurchases[Index], abOwned)
	EndWhile
EndFunction

; What is taken back also forgets what the player chose for it.
Function SetOneOwned(BSC_Purchase akPurchase, Bool abOwned)
	If !akPurchase
	ElseIf abOwned
		akPurchase.SetOwned(True)
	Else
		akPurchase.StartOver()
	EndIf
EndFunction
