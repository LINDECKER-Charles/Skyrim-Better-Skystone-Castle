ScriptName BSC_DecorThemes Extends ObjectReference
{Decides every marker of the decoration themes from the globals: the active theme, the elements owned, the trial. Nothing else enables or
disables them. Safe to run at any time, as often as wanted: it only touches the markers whose state differs, the ones to turn off first. The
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
Int Property Release = 5 AutoReadOnly
{Raise it in a release that moves pieces from one marker to another: every save then cycles every marker once. Not named Version as it was before:
a save made in the middle of a change of walls still runs the former code, which would read the new number and set Refreshed without its work done.}

; Variables of an instance that a save already holds keep their saved values: none of them may rely on its initial value but Refreshed,
; whose instance only exists from this version on.
BSC_ThemeElement Trying
Float TrialEnds
Int Refreshed = 5 ; that of Release: a new instance finds the markers as the plugin starts them, and has nothing to repair
Bool Busy
Bool Again
Form[] Applied   ; Markers as last applied
Bool[] AppliedOn ; their states as last applied
Int Run          ; grows with each load: a save may hold a change of walls of an older version in the middle of its wait, which gives up when this has moved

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
	While Again
		Again = False
		Update()
	EndWhile
	Busy = False
EndFunction

; Asked when a game is loaded. A save made in the middle of Apply may come back without its running call, if the script changed in the
; meantime: Busy would then stay set for good. Two calls at once only both write the same wanted states.
Function Loaded()
	Busy = False
	Again = False
	Run += 1
EndFunction

; Whether this save comes from a version whose rooms or markers were not those of now, and has not been brought up to date yet.
Bool Function IsBehind()
	Return Refreshed < Release
EndFunction

; Whether it comes from before that number of Release.
Bool Function IsOlderThan(Int aiRelease)
	Return Refreshed < aiRelease
EndFunction

Function Update()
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

	Bool[] Was = States(All)
	Bool Cycling = Refreshed < Release
	Int Steps = CountChanges(Was, Wanted)
	BSC_Progress Sign = BSC_Progress.Get()
	If Cycling
		Steps += All.Length + IdleLayers.GetSize()
	EndIf
	; Cycling every marker is too long for a black screen: only the messages say how far it is.
	If Sign
		Sign.Begin("Decoration of the castle", Steps, !Cycling)
	EndIf
	Switch(All, Was, Wanted, Sign)
	If Sign
		Sign.Finish()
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
Function Switch(Form[] All, Bool[] Was, Bool[] Wanted, BSC_Progress akSign)
	Toggle(All, Was, Wanted, False, akSign) ; off first: two themes never stand in one place
	Toggle(All, Was, Wanted, True, akSign)
	Applied = All
	AppliedOn = Wanted
	If Refreshed < Release
		Refresh(All, Wanted, akSign)
		Refreshed = Release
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

Function Toggle(Form[] akAll, Bool[] akWas, Bool[] akWanted, Bool abOn, BSC_Progress akSign)
	Int Index = akAll.Length
	While Index > 0
		Index -= 1
		If akWanted[Index] == abOn && akWas[Index] != abOn
			ObjectReference Marker = akAll[Index] as ObjectReference
			If !Marker
			ElseIf abOn
				Marker.EnableNoWait()
			Else
				Marker.DisableNoWait()
			EndIf
			If akSign
				akSign.Step()
			EndIf
		EndIf
	EndWhile
EndFunction

; Cycles every marker once with the waiting calls, so that children whose own state was stored in the save catch up with it.
Function Refresh(Form[] akAll, Bool[] akOn, BSC_Progress akSign)
	Int Index = akAll.Length
	While Index > 0
		Index -= 1
		Cycle(akAll[Index] as ObjectReference, akOn[Index])
		If akSign
			akSign.Step()
		EndIf
	EndWhile
	Form[] Unused = ToArray(IdleLayers)
	Index = Unused.Length
	While Index > 0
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
