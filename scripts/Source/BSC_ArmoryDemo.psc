ScriptName BSC_ArmoryDemo Extends Quest
{Fills the Deep Armory with show pieces, just to see it full: an option of the menu, off until the player asks. The pieces are scenery, already in the
room and hidden: nothing is created, given, moved or taken, and no container, rack or inventory is touched. What shows them is whether their markers are
enabled: nothing else to put right after a game is loaded, or after an update of the mod. An empty mannequin turns invisible under the armor shown in its
place, and visible again once the player dresses it, or switches the option off.
A quest of its own, looked up by FormID: callers test for None.}

; None of these relies on an initial value: a save made before this script existed starts them all at False.
Bool Asked   ; the menu asked for a change that is not made yet
Bool Wanted
Bool Told    ; the player was told, this time in the room, that these are show pieces
Bool Faded   ; a mannequin was made invisible, and not all of them were made visible again since
Int Round    ; changes with each pass over the whole room: an older one that is still running gives up

; BSC_ArmoryDemoQuest
BSC_ArmoryDemo Function Get() Global
	Return Game.GetFormFromFile(0x0F0019, BSC_Hall.PluginName()) as BSC_ArmoryDemo
EndFunction

; BSC_ArmoryDemoMarkers: the marker of everything that stays whatever the player does, then the one of each place that the player fills.
FormList Function Markers()
	Return Game.GetFormFromFile(0x0F001A, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_ArmoryDemoAreas: a list for each part of the room. In it, each place that the player fills, a rack or a mannequin, then its marker.
FormList Function Areas()
	Return Game.GetFormFromFile(0x0F001C, BSC_Hall.PluginName()) as FormList
EndFunction

; ---- For the menu

Bool Function IsBuilt()
	BSC_DeepArmory Armory = BSC_DeepArmory.Get()
	Return Armory && Armory.IsOwned()
EndFunction

Bool Function IsWaiting()
	Return Asked
EndFunction

; What the player asked for last.
Bool Function IsOn()
	If Asked
		Return Wanted
	EndIf
	Return IsShown()
EndFunction

; Updates only run once the game is unpaused: the menu never waits for the room.
Function Ask(Bool abShown)
	Wanted = abShown
	Asked = True
	If !IsRunning()
		Start() ; a quest that starts with the game does not always start in a save made before it existed
	EndIf
	RegisterForSingleUpdate(0.1)
EndFunction

; For whoever hears that a game was loaded: whatever became of the last update, the room is looked after again.
Function Loaded()
	Told = False
	If Asked || Faded || IsShown()
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

; ---- The pieces

Bool Function IsShown()
	ObjectReference All = Markers().GetAt(0) as ObjectReference
	Return All && !All.IsDisabled()
EndFunction

; Nothing runs once the pieces are hidden and every mannequin is visible.
Event OnUpdate()
	If Asked
		Asked = False
		Told = False
		Show(Wanted && IsBuilt())
	ElseIf IsShown()
		If IsBuilt()
			Watch()
		Else
			Show(False) ; sold back, or everything started over
		EndIf
	ElseIf Faded && IsPlayerHere()
		TurnPlaces(False, False, None)
	EndIf
	If Asked || Faded || IsShown()
		RegisterForSingleUpdate(3.0)
	EndIf
EndEvent

Function Show(Bool abShown)
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Deep Armory", Markers().GetSize(), False)
	EndIf
	TurnMarker(Markers().GetAt(0) as ObjectReference, abShown)
	TurnPlaces(abShown, False, Sign)
	If Sign
		Sign.Finish()
	EndIf
EndFunction

; A place that holds something of the player keeps it, without its show piece. With abNear, only the ones around the player. akSign is open, or None.
; The menu can ask for the opposite meanwhile: this one then stops where it is, and the next goes over every place again.
Function TurnPlaces(Bool abShown, Bool abNear, BSC_Progress akSign)
	Round += 1
	Int Mine = Round
	Bool Here = IsPlayerHere()
	Actor Player = Game.GetPlayer()
	FormList All = Areas()
	Int Number = All.GetSize()
	While Number > 0
		Number -= 1
		FormList Area = All.GetAt(Number) as FormList
		If !abNear || Player.GetDistance(Area.GetAt(0) as ObjectReference) < 1000.0
			Int Index = Area.GetSize()
			If akSign
				akSign.Step(Index / 2)
			EndIf
			While Index > 1
				Index -= 2
				If Asked || Mine != Round
					Return
				EndIf
				TurnPlace(Area.GetAt(Index) as ObjectReference, Area.GetAt(Index + 1) as ObjectReference, abShown, Mine)
			EndWhile
		EndIf
	EndWhile
	If !abShown && Here && IsPlayerHere()
		Faded = False
	EndIf
EndFunction

Function TurnPlace(ObjectReference akPlace, ObjectReference akMarker, Bool abShown, Int aiRound)
	MannequinActivatorSCRIPT Body = akPlace as MannequinActivatorSCRIPT
	Bool Shown = abShown && !IsUsed(akPlace, Body)
	If Asked || aiRound != Round
		Return
	EndIf
	TurnMarker(akMarker, Shown)
	If Body
		If Shown
			; Each time: the game draws a mannequin afresh whenever the player comes back.
			Faded = True
			Body.SetAlpha(0.0)
		ElseIf Faded
			Body.SetAlpha(1.0)
		EndIf
	EndIf
EndFunction

Function TurnMarker(ObjectReference akMarker, Bool abShown)
	If akMarker && akMarker.IsDisabled() == abShown
		If abShown
			akMarker.Enable()
		Else
			akMarker.Disable()
		EndIf
	EndIf
EndFunction

; The game hides the handle of a rack in use. It also starts hidden, until the player comes to the room for the first time: the script of the rack
; then knows of no weapon. And it shows for a moment when the player comes back, over a weapon that hangs there: what the script knows is then
; looked for on the rack. The next rack is 44 units aside, and no weapon hangs more than 36 from the middle of its own.
Bool Function IsUsed(ObjectReference akPlace, MannequinActivatorSCRIPT akBody)
	If akBody
		Return akBody.GetNumItems() > 0
	EndIf
	WeaponRackActivateSCRIPT Rack = akPlace as WeaponRackActivateSCRIPT
	If !Rack || !Rack.PlayersDroppedWeapon
		Return False
	ElseIf akPlace.IsDisabled()
		Return True
	EndIf
	ObjectReference Hung = Rack.PlayersDroppedWeapon
	Return Hung.GetParentCell() && Hung.GetParentCell() == akPlace.GetParentCell() && Math.Abs(Hung.GetPositionX() - akPlace.GetPositionX()) < 40.0 && Math.Abs(Hung.GetPositionY() - akPlace.GetPositionY()) < 40.0 && Math.Abs(Hung.GetPositionZ() - akPlace.GetPositionZ()) < 130.0
EndFunction

Bool Function IsPlayerHere()
	ObjectReference All = Markers().GetAt(0) as ObjectReference
	Return All && Game.GetPlayer().GetParentCell() == All.GetParentCell()
EndFunction

; While the player is in the room: says once what they are looking at, then follows what they hang up, put on or take back around them.
Function Watch()
	If !IsPlayerHere()
		Told = False
		Return
	EndIf
	Bool Seen = Told
	If !Told
		Told = True
		Debug.Notification("The show pieces of the Deep Armory cannot be taken. Your own things still can.")
	EndIf
	TurnPlaces(True, Seen, None) ; all of them first: the game drew every mannequin afresh
EndFunction
