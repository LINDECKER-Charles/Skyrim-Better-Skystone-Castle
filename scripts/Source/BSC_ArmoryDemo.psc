ScriptName BSC_ArmoryDemo Extends Quest
{Fills the Deep Armory with show pieces, just to see it full: an option of the menu, off until the player asks. The pieces are scenery, already in the
room and hidden: nothing is created, given, moved or taken, and no container, rack or inventory is touched. What shows them is whether their markers are
enabled: nothing else to put right after a game is loaded, or after an update of the mod.
A quest of its own, looked up by FormID: callers test for None.}

; None of these relies on an initial value: a save made before this script existed starts them all at False.
Bool Asked   ; the menu asked for a change that is not made yet
Bool Wanted
Bool Told    ; the player was told, this time in the room, that these are show pieces

; BSC_ArmoryDemoQuest
BSC_ArmoryDemo Function Get() Global
	Return Game.GetFormFromFile(0x0F0019, BSC_Hall.PluginName()) as BSC_ArmoryDemo
EndFunction

; BSC_ArmoryDemoMarkers: the marker of everything but the weapons, then the one of each rack.
FormList Function Markers()
	Return Game.GetFormFromFile(0x0F001A, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_ArmoryDemoRacks: the racks, one step behind their markers.
FormList Function Racks()
	Return Game.GetFormFromFile(0x0F001B, BSC_Hall.PluginName()) as FormList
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

; ---- The pieces

Bool Function IsShown()
	ObjectReference All = Markers().GetAt(0) as ObjectReference
	Return All && !All.IsDisabled()
EndFunction

; Nothing runs while the pieces are hidden.
Event OnUpdate()
	If Asked
		Asked = False
		Show(Wanted && IsBuilt())
		Told = False
	ElseIf IsShown()
		If IsBuilt()
			Watch()
		Else
			Show(False) ; sold back, or everything started over
		EndIf
	EndIf
	If Asked || IsShown()
		RegisterForSingleUpdate(3.0)
	EndIf
EndEvent

Function Show(Bool abShown)
	FormList Shown = Markers()
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Deep Armory", Shown.GetSize(), False)
	EndIf
	Turn(Shown.GetAt(0) as ObjectReference, abShown)
	If Sign
		Sign.Step()
	EndIf
	ShowWeapons(abShown, Sign)
	If Sign
		Sign.Finish()
	EndIf
EndFunction

; A rack that holds something of the player keeps it, without its show piece. akSign is open, or None.
Function ShowWeapons(Bool abShown, BSC_Progress akSign)
	FormList Shown = Markers()
	FormList Held = Racks()
	Int Index = Held.GetSize()
	While Index > 0
		Index -= 1
		Turn(Shown.GetAt(Index + 1) as ObjectReference, abShown && !IsUsed(Held.GetAt(Index) as ObjectReference))
		If akSign
			akSign.Step()
		EndIf
	EndWhile
EndFunction

Function Turn(ObjectReference akMarker, Bool abShown)
	If akMarker && akMarker.IsDisabled() == abShown
		If abShown
			akMarker.Enable()
		Else
			akMarker.Disable()
		EndIf
	EndIf
EndFunction

; The game hides the handle of a rack in use. It also starts hidden, until the player comes to the room for the first time: the script of the rack
; then knows of no weapon.
Bool Function IsUsed(ObjectReference akRack)
	If !akRack || !akRack.IsDisabled()
		Return False
	EndIf
	WeaponRackActivateSCRIPT Rack = akRack as WeaponRackActivateSCRIPT
	Return Rack && Rack.PlayersDroppedWeapon
EndFunction

; While the player is in the room: says once what they are looking at, then follows what they hang on the racks or take from them. The racks are all on
; one floor.
Function Watch()
	Actor Player = Game.GetPlayer()
	ObjectReference Rack = Racks().GetAt(0) as ObjectReference
	If !Rack || Player.GetParentCell() != Rack.GetParentCell()
		Told = False
		Return
	EndIf
	If !Told
		Told = True
		Debug.Notification("The Deep Armory is filled with show pieces: nothing here can be taken.")
	EndIf
	If Math.Abs(Player.GetPositionZ() - Rack.GetPositionZ()) < 400.0
		ShowWeapons(True, None)
	EndIf
EndFunction
