ScriptName BSC_DecorThemes Extends ObjectReference
{Decides every marker of the decoration themes from the globals: the active theme, the elements owned, the trial, the level of detail. Nothing else enables or
disables them. What a layer has in a room of the Collection Hall that may close follows the room too: see BSC_HallRooms. Safe to run at any time, as often as wanted: it only touches the markers whose state differs, the ones to turn off first. The
castle's own walls are none of them: BSC_ThemeShells keeps those up.}

GlobalVariable Property Theme Auto
{Number of the theme the castle follows, from 1.}
FormList Property Themes Auto
{The BSC_Theme references, in the order of their numbers.}
FormList Property Markers Auto
{Every marker it applies: the showroom sets, the fixtures, the element markers, the carried layers.}
FormList Property Fixtures Auto
{The markers of Markers that the bare castle shows and that an element may hide.}
FormList Property IdleLayers Auto
{Layers that no element carries. Only Refresh touches them.}
FormList Property StartsOn Auto
{The markers of Markers that the plugin starts on. A marker this script has never applied is still in that state.}
Message Property TryingMessage Auto
Float Property TrialHours = 2.0 AutoReadOnly
Int Property Release = 6 AutoReadOnly
{Raise it in a release that moves pieces from one marker to another: every save then cycles every marker once. Not named Version as it was before:
a save made in the middle of a change of walls still runs the former code, which would read the new number and set Refreshed without its work done.}

; Variables of an instance that a save already holds keep their saved values: none of them may rely on its initial value but Refreshed,
; whose instance only exists from this version on.
BSC_ThemeElement Trying
Float TrialEnds
Int Refreshed = 6 ; that of Release: a new instance finds the markers as the plugin starts them, and has nothing to repair
Bool Busy
Bool Again
Form[] Applied   ; Markers as last applied
Bool[] AppliedOn ; their states as last applied
Int Run          ; grows with each load: a save may hold a pass in the middle of its work, which gives up when this has moved
; Of the lowest level of detail, which also hides the glass of the Great Library.
Bool AtLowest    ; the last pass found that level
Bool GlassDue    ; the places of the library have not been asked to look at the level since it changed, or since a game was loaded among them
Bool Unsaid      ; the player is to be told that the glass stays

; BSC_DecorThemesRef: the literal is checked against the plugin by the audit and check-repo.
BSC_DecorThemes Function Get() Global
	Return Game.GetFormFromFile(0x0F0001, BSC_Hall.PluginName()) as BSC_DecorThemes
EndFunction

Function Apply()
	If Busy
		Again = True
		Return
	EndIf
	Busy = True
	Again = True
	Int Mine = Run
	While Again && Mine == Run
		Again = False
		Update(Mine)
	EndWhile
	If Mine == Run
		Busy = False
	EndIf
EndFunction

; Asked when a game is loaded. A save made in the middle of Apply may come back without its running call, if the script changed in the
; meantime: Busy would then stay set for good. When the call does come back it stops at its next marker: the pass that follows the load does the work.
Function Loaded()
	Busy = False
	Again = False
	Run += 1
	If AtLowest && IsInLibrary()
		GlassDue = True ; no save keeps a shape hidden. From anywhere else, each place hides its own when the room loads
	EndIf
EndFunction

; Whether this save comes from a version whose markers were those of an older release than this one, and has not been brought up to date yet.
Bool Function IsOlderThan(Int aiRelease)
	Return Refreshed < aiRelease
EndFunction

; aiRun is the Run it belongs to: a game loaded meanwhile stops it, for the pass that follows the load may want something else.
Function Update(Int aiRun)
	If !Markers || Markers.GetSize() == 0 || !Themes
		Return
	EndIf
	BSC_Theme Current = Themes.GetAt(ActiveTheme() - 1) as BSC_Theme
	BSC_ThemeShells Shells = BSC_ThemeShells.Get()
	If !Current || !Shells
		Return ; a reference added to an older save may not have its script yet: the next call does the work
	EndIf

	Shells.Stand(!Applied) ; nothing was ever applied: no wall was ever hidden
	Form[] All = Markers.ToArray()
	Bool[] Wanted = Utility.CreateBoolArray(All.Length)
	Float Now = Utility.GetCurrentGameTime()
	If Trying && Now >= TrialEnds
		Trying = None
	EndIf
	MarkList(All, Fixtures, Wanted, True)
	MarkOne(All, Current.Showroom, Wanted, True)
	Form[] Elements = ToArray(Current.Elements)
	MarkElements(All, Elements, Wanted, True)  ; what the effective elements show
	MarkElements(All, Elements, Wanted, False) ; then what they hide: hiding wins
	Int Level = BSC_Detail.Level()
	MarkDetail(All, Wanted, Level)
	BSC_HallRooms HallRooms = BSC_HallRooms.Get()
	If HallRooms
		HallRooms.MarkPairs(All, Wanted)
	EndIf

	Bool[] Was = States(All)
	Bool Cycling = Refreshed < Release
	Int Steps = CountChanges(Was, Wanted)
	BSC_Progress Sign = BSC_Progress.Get()
	If Cycling
		Steps += All.Length + IdleLayers.GetSize()
	EndIf
	If aiRun != Run
		Return
	EndIf
	; Cycling every marker is too long for a black screen: only the messages say how far it is.
	If Sign
		Sign.Begin("Decoration of the castle", Steps, !Cycling)
	EndIf
	Switch(All, Was, Wanted, Sign, aiRun)
	If Sign && aiRun == Run ; a load has closed it: the one that is open now belongs to someone else
		Sign.Finish()
	EndIf
	If aiRun == Run
		FollowLevel(Level)
	EndIf
EndFunction

Int Function CountChanges(Bool[] akWas, Bool[] akWanted)
	Int Count = 0
	Int Index = akWas.Length
	While Index > 0
		Index -= 1
		Count += (akWas[Index] != akWanted[Index]) as Int
	EndWhile
	Return Count
EndFunction

; akSign may be None; otherwise its caller opened it, and closes it however this ends.
Function Switch(Form[] All, Bool[] Was, Bool[] Wanted, BSC_Progress akSign, Int aiRun)
	If aiRun != Run
		Return ; darkening the screen takes seconds, and Was may be out of date since
	EndIf
	; Was follows each marker as it turns: a save made on the way knows how far this went, whatever is wanted once it is loaded.
	Applied = All
	AppliedOn = Was
	Toggle(All, Was, Wanted, False, akSign, aiRun) ; off first: two themes never stand in one place
	Toggle(All, Was, Wanted, True, akSign, aiRun)
	If Refreshed < Release
		Refresh(All, Wanted, akSign, aiRun)
		If aiRun == Run
			Refreshed = Release
		EndIf
	EndIf
	If aiRun != Run
		Return
	EndIf
	BSC_Atmosphere Atmosphere = BSC_Atmosphere.Get()
	If Atmosphere
		If !Atmosphere.IsRunning()
			Atmosphere.Start() ; a quest that starts with the game does not always start in a save made before it existed
		EndIf
		Atmosphere.Apply()
	EndIf
EndFunction

; Whether the castle shows this element now.
Bool Function IsShown(BSC_ThemeElement akElement)
	Return akElement.Theme == ActiveTheme() && IsEffective(akElement)
EndFunction

; The state of each marker: as last applied, or as the plugin starts it when this script has never applied it. No native call per marker.
Bool[] Function States(Form[] akAll)
	Bool[] Result = Utility.CreateBoolArray(akAll.Length)
	Form[] Starting
	Bool HasStarting = False
	Int Index = akAll.Length
	While Index > 0
		Index -= 1
		Int Known = -1
		If Applied
			If Index < Applied.Length && Applied[Index] == akAll[Index]
				Known = Index
			Else
				Known = Applied.Find(akAll[Index])
			EndIf
		EndIf
		If Known >= 0 && Known < AppliedOn.Length
			Result[Index] = AppliedOn[Known]
		Else
			If !HasStarting
				Starting = ToArray(StartsOn)
				HasStarting = True
			EndIf
			Result[Index] = Starting.Find(akAll[Index]) >= 0
		EndIf
	EndWhile
	Return Result
EndFunction

Function Toggle(Form[] akAll, Bool[] akWas, Bool[] akWanted, Bool abOn, BSC_Progress akSign, Int aiRun)
	Int Index = akAll.Length
	While Index > 0
		Index -= 1
		If akWanted[Index] == abOn && akWas[Index] != abOn
			If aiRun != Run
				Return
			EndIf
			ObjectReference Marker = akAll[Index] as ObjectReference
			If !Marker
			ElseIf abOn
				Marker.EnableNoWait()
			Else
				Marker.DisableNoWait()
			EndIf
			akWas[Index] = abOn
			If akSign
				akSign.Step()
			EndIf
		EndIf
	EndWhile
EndFunction

; Cycles every marker once with the waiting calls, so that children whose own state was stored in the save catch up with it.
Function Refresh(Form[] akAll, Bool[] akOn, BSC_Progress akSign, Int aiRun)
	Int Index = akAll.Length
	While Index > 0 && aiRun == Run
		Index -= 1
		Cycle(akAll[Index] as ObjectReference, akOn[Index])
		If akSign
			akSign.Step()
		EndIf
	EndWhile
	Form[] Unused = ToArray(IdleLayers)
	Index = Unused.Length
	While Index > 0 && aiRun == Run
		Index -= 1
		Cycle(Unused[Index] as ObjectReference, False)
		If akSign
			akSign.Step()
		EndIf
	EndWhile
EndFunction

Function Cycle(ObjectReference akMarker, Bool abOn)
	If !akMarker
	ElseIf abOn
		akMarker.Disable()
		akMarker.Enable()
	Else
		akMarker.Enable()
		akMarker.Disable()
	EndIf
EndFunction

Bool Function IsEffective(BSC_ThemeElement akElement)
	Return akElement.IsOwned() || akElement == Trying
EndFunction

Function MarkElements(Form[] akAll, Form[] akElements, Bool[] akWanted, Bool abShown)
	Int Index = akElements.Length
	While Index > 0
		Index -= 1
		BSC_ThemeElement Element = akElements[Index] as BSC_ThemeElement
		If Element && IsEffective(Element)
			If abShown
				MarkOne(akAll, Element.Marker, akWanted, True)
				MarkList(akAll, Element.Carries, akWanted, True)
			Else
				MarkList(akAll, Element.Replaces, akWanted, False)
			EndIf
		EndIf
	EndWhile
EndFunction

; What the level of detail makes of it, last. A layer that shows gives way to its sets, copies of a part of its pieces. The sets of a layer that does not show
; stay off, and so does every set at level 0: nothing has marked them.
Function MarkDetail(Form[] akAll, Bool[] akWanted, Int aiLevel)
	Form[] Always = ToArray(BSC_Detail.Always())
	Int Index = Always.Length
	While Index > 0
		Index -= 1
		MarkOne(akAll, Always[Index], akWanted, aiLevel <= Index)
	EndWhile
	If aiLevel == 0
		Return
	EndIf

	Form[] Layers = ToArray(BSC_Detail.Layers())
	Form[] Quarter = ToArray(BSC_Detail.Quarter())
	Form[] Half = ToArray(BSC_Detail.Half())
	Form[] Rest = ToArray(BSC_Detail.Rest())
	If Quarter.Length != Layers.Length || Half.Length != Layers.Length || Rest.Length > Layers.Length
		Return ; nobody knows which set belongs to which layer: they all stay whole
	EndIf
	Index = Layers.Length
	If aiLevel == 1
		Index = Rest.Length ; only the big books
	EndIf
	While Index > 0
		Index -= 1
		Int Layer = akAll.Find(Layers[Index])
		If Layer >= 0 && akWanted[Layer]
			akWanted[Layer] = False
			MarkOne(akAll, Quarter[Index], akWanted, True)
			If aiLevel < 3
				MarkOne(akAll, Half[Index], akWanted, True)
			EndIf
			If aiLevel == 1
				MarkOne(akAll, Rest[Index], akWanted, True)
			EndIf
		EndIf
	EndWhile
EndFunction

Function MarkList(Form[] akAll, FormList akList, Bool[] akWanted, Bool abShown)
	Form[] Items = ToArray(akList)
	Int Index = Items.Length
	While Index > 0
		Index -= 1
		MarkOne(akAll, Items[Index], akWanted, abShown)
	EndWhile
EndFunction

; A marker missing from Markers is skipped, never written at -1. The audit makes sure it does not happen.
Function MarkOne(Form[] akAll, Form akMarker, Bool[] akWanted, Bool abShown)
	If akMarker
		Int Index = akAll.Find(akMarker)
		If Index >= 0
			akWanted[Index] = abShown
		EndIf
	EndIf
EndFunction

; An empty or missing list gives an empty array rather than None.
Form[] Function ToArray(FormList akList)
	If !akList || akList.GetSize() == 0
		Return Utility.CreateFormArray(0)
	EndIf
	Return akList.ToArray()
EndFunction

Int Function ActiveTheme()
	Int Active = Theme.GetValueInt()
	If Active < 1 || Active > Themes.GetSize()
		Active = 1
		Theme.SetValueInt(1)
	EndIf
	Return Active
EndFunction

BSC_Theme Function ThemeNumber(Int aiTheme)
	If aiTheme < 1 || aiTheme > Themes.GetSize()
		Return None
	EndIf
	Return Themes.GetAt(aiTheme - 1) as BSC_Theme
EndFunction

; The castle follows the theme now, whatever is owned of it. Free and always allowed. False when it already did.
Bool Function Choose(Int aiTheme)
	If !Pick(aiTheme)
		Return False
	EndIf
	Apply()
	Message Chosen = ThemeNumber(aiTheme).ChosenMessage
	If Chosen
		Chosen.Show()
	EndIf
	Return True
EndFunction

; Choose without applying nor saying anything, for a menu: the caller applies once it closes.
Bool Function Pick(Int aiTheme)
	If aiTheme == ActiveTheme() || !ThemeNumber(aiTheme)
		Return False
	EndIf
	Theme.SetValueInt(aiTheme)
	Trying = None
	Return True
EndFunction

; For two hours, the castle shows the element as if it were owned. One trial at a time: a new one replaces the old one.
Function Try(BSC_ThemeElement akElement)
	Trying = akElement
	TrialEnds = Utility.GetCurrentGameTime() + TrialHours / 24.0
	Apply()
	TryingMessage.Show()
	RegisterForSingleUpdateGameTime(TrialHours)
EndFunction

; Its global is already written. Buying ends any trial.
Function Bought(BSC_ThemeElement akElement)
	Trying = None
	Apply()
EndFunction

; The end of a trial: each Try replaces the update of the one before, so this one is the current trial's. Clearing it here does not depend
; on the time comparing exactly. A game loaded after the end is right anyway: Apply checks the time.
Event OnUpdateGameTime()
	Trying = None
	Apply()
EndEvent

Int Function OwnedCount(Int aiTheme)
	BSC_Theme Found = ThemeNumber(aiTheme)
	If !Found
		Return 0
	EndIf
	Return Found.OwnedCount()
EndFunction

; The writers below only write the globals: the caller applies.
Function SetAllOwned(Bool abOwned)
	Int Number = Themes.GetSize()
	While Number > 0
		SetOwned(Number, abOwned)
		Number -= 1
	EndWhile
EndFunction

Function SetOwned(Int aiTheme, Bool abOwned)
	BSC_Theme Found = ThemeNumber(aiTheme)
	If Found
		Found.SetAllOwned(abOwned)
	EndIf
EndFunction

; As in a new game: nothing owned, the first theme, no trial.
Function StartOver()
	SetAllOwned(False)
	Theme.SetValueInt(1)
	Trying = None
EndFunction

; The next Apply cycles every marker once: it repairs a save whose pieces disagree with their markers.
Function RequestRefresh()
	Refreshed = 0
EndFunction

; ---- The glass of the Great Library, which the lowest level of detail hides: no marker does it. Nothing here runs above that level.

Function FollowLevel(Int aiLevel)
	If (aiLevel == 3) != AtLowest
		AtLowest = !AtLowest
		GlassDue = True
		Unsaid = AtLowest && !BSC_Glass.IsSupported()
	EndIf
	If GlassDue
		RegisterForSingleUpdate(0.1)
	EndIf
EndFunction

; Away from the pass that asked for it: whoever reads a message would keep the works waiting, maybe behind a black screen.
Event OnUpdate()
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign && Sign.Percent() >= 0
		RegisterForSingleUpdate(1.0)
		Return
	EndIf
	If Unsaid
		Unsaid = False
		Message GlassStays = BSC_Detail.GlassStays()
		If GlassStays
			GlassStays.Show()
		EndIf
	EndIf
	AskPlaces()
EndEvent

; The places can only be asked in their room. Until the player comes there, each loading screen may be the door of it.
Event OnMenuClose(String asMenu)
	AskPlaces()
EndEvent

Function AskPlaces()
	If !GlassDue || !BSC_Glass.IsSupported()
		Return
	EndIf
	If IsInLibrary()
		GlassDue = False
		UnregisterForMenu("Loading Menu")
		BSC_Glass.AskPlaces(Game.GetPlayer())
	Else
		RegisterForMenu("Loading Menu")
	EndIf
EndFunction

Bool Function IsInLibrary()
	ObjectReference Inside = BSC_Library.Spare()
	Return Inside && Inside.GetParentCell() == Game.GetPlayer().GetParentCell()
EndFunction
