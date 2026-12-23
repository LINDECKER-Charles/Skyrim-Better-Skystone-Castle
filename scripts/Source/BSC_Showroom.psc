ScriptName BSC_Showroom Extends ObjectReference
{Shows as glass, on the stands of the showroom, what the player does not own yet of the active theme, and puts a sign by the element on
trial. The real pieces follow the markers of BSC_DecorThemes. The glass has markers of its own, which nothing else touches: the marker of an
element is also off while the castle follows another theme, so its opposite would show the glass of three themes at once.}

FormList Property Casts Auto
{One list per theme, in the order of their numbers: the glass markers of its elements, in the order of the elements. All start disabled.}
FormList Property Spots Auto
{Where the sign of a trial goes, one per stand, in the order of the stands.}
ObjectReference Property TrialSign Auto

Float Property Rest = 5.0 AutoReadOnly
{Seconds between two looks at the trial, which ends by itself, and at the theme, which the configuration menu also changes.}

; Saves hold this instance: a variable added since then starts at 0 or False in them, whatever its initial value says.
Int Shown ; number of the theme whose glass is on, 0 before the first visit
Int SignAt ; number of the stand where the sign is, 0 when it is put away
BSC_ThemeElement OnTrial
Int Looks ; looks left to check that the markers took the states they were given
Bool IsFaded ; a game was loaded in the room: its glass is stone until it is shown again

; BSC_ShowroomRef: the literal is checked against the plugin by the audit and check-repo.
BSC_Showroom Function Get() Global
	Return Game.GetFormFromFile(0x0F0007, BSC_Hall.PluginName()) as BSC_Showroom
EndFunction

; After anything that may change what the stands show.
Function Changed() Global
	BSC_Showroom Room = Get()
	If Room && Room.IsVisited()
		Room.Refresh()
	EndIf
EndFunction

; After a game is loaded. Glass is a change of the 3D, which no save keeps: the pieces come back in the pale stone of the plugin, and the game
; does not always tell them that their 3D is new. The door of the room makes an autosave, so this is how many visits start again.
Function Loaded() Global
	BSC_Showroom Room = Get()
	If Room && Room.IsVisited()
		Room.Fade()
	EndIf
EndFunction

Function Fade()
	IsFaded = True
	RegisterForSingleUpdate(1.0)
EndFunction

; A save made in the showroom: the player is already there.
Event OnInit()
	If IsVisited()
		Open()
	EndIf
EndEvent

Event OnCellAttach()
	Open()
EndEvent

Event OnUpdate()
	If !IsVisited()
		Return ; OnCellAttach starts again
	EndIf
	If IsFaded
		IsFaded = False
		ShowAgain()
	EndIf
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes && (Looks > 0 || Themes.ActiveTheme() != Shown || (OnTrial && (OnTrial.IsOwned() || !Themes.IsEffective(OnTrial))))
		Refresh()
	EndIf
	RegisterForSingleUpdate(Rest)
EndEvent

Function Open()
	Refresh()
	RegisterForSingleUpdate(Rest)
EndFunction

Bool Function IsVisited()
	Cell Here = GetParentCell()
	Return Here && Here.IsAttached()
EndFunction

; Loads the 3D of the glass on show again: each piece hears of it and turns to glass.
Function ShowAgain()
	If Shown < 1 || !Casts
		Return
	EndIf
	FormList Glass = Casts.GetAt(Shown - 1) as FormList
	If !Glass
		Return
	EndIf
	Form[] Markers = Glass.ToArray()
	Int Index = Markers.Length
	While Index > 0
		Index -= 1
		ObjectReference Marker = Markers[Index] as ObjectReference
		If Marker && !Marker.IsDisabled()
			; One after the other: enabled in the same frame, nothing would load.
			Marker.Disable()
			Marker.Enable()
		EndIf
	EndWhile
	Looks = 1
EndFunction

; Safe at any time. Two calls at once only write the same states; if the player changed something in between, the next look puts it right.
; A marker takes its state some frames after it is asked to, so one that is asked twice in a row may keep the first: the next look asks again.
Function Refresh()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If !Themes || !Casts
		Return
	EndIf
	Int Active = Themes.ActiveTheme()
	BSC_Theme Current = Themes.ThemeNumber(Active)
	FormList Glass = Casts.GetAt(Active - 1) as FormList
	If !Current || !Glass
		Return ; a reference added to an older save may not have its script yet
	EndIf
	If Shown != Active
		Looks = 1
		Shown = Active
	EndIf
	If Looks > 0
		Looks -= 1
		Int Other = Casts.GetSize()
		While Other > 0
			If Other != Active
				PutAway(Casts.GetAt(Other - 1) as FormList)
			EndIf
			Other -= 1
		EndWhile
	EndIf

	Form[] Elements = Current.Elements.ToArray()
	Form[] Markers = Glass.ToArray()
	BSC_ThemeElement Tried
	Int Stand = 0
	Int Index = Markers.Length
	While Index > 0
		Index -= 1
		BSC_ThemeElement Element
		If Index < Elements.Length
			Element = Elements[Index] as BSC_ThemeElement
		EndIf
		Bool IsReal = Element && Themes.IsEffective(Element)
		Turn(Markers[Index] as ObjectReference, !IsReal)
		If IsReal && !Element.IsOwned()
			Tried = Element
			Stand = Index + 1
		EndIf
	EndWhile
	OnTrial = Tried
	PlaceSign(Stand)
EndFunction

Function PutAway(FormList akGlass)
	If !akGlass
		Return
	EndIf
	Form[] Markers = akGlass.ToArray()
	Int Index = Markers.Length
	While Index > 0
		Index -= 1
		Turn(Markers[Index] as ObjectReference, False)
	EndWhile
EndFunction

Function Turn(ObjectReference akMarker, Bool abOn)
	If !akMarker || akMarker.IsDisabled() != abOn
		Return
	EndIf
	Looks = 1
	If abOn
		akMarker.EnableNoWait()
	Else
		akMarker.DisableNoWait()
	EndIf
EndFunction

; aiStand: its number, 0 for none.
Function PlaceSign(Int aiStand)
	If aiStand == SignAt || !TrialSign || !Spots
		Return
	EndIf
	SignAt = aiStand
	TrialSign.Disable()
	If aiStand > 0 && aiStand <= Spots.GetSize()
		TrialSign.MoveTo(Spots.GetAt(aiStand - 1) as ObjectReference)
		TrialSign.Enable()
	EndIf
EndFunction
