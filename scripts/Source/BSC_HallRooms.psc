ScriptName BSC_HallRooms Extends BSC_LastVisit
{Shows the rooms of the Collection Hall whose patch is installed, with those on the way to them, and walls the others off: see docs/mods/hall-rooms.md. Everything starts open.
A room opens at once, and only closes while the player is out of the hall. What he left there, and whoever is still there, comes to the entrance at his next visit.}

FormList Property Rooms Auto
{The marker of each room that may close, in the order of the tables below. They may know rooms that this version of the plugin does not have yet.}
FormList Property Doorways Auto
{The marker of each doorway that may close: its arch follows it, and its wall the other way round.}
FormList Property Visited Auto
{A global for each room, 1 while it shows: the guests only go there then.}
FormList Property Layers Auto
{One list for each room: the markers of the themes and of the levels of detail that have something there.}
FormList Property Pairs Auto
{One list for each room, beside the one of Layers: the marker of what each of these layers has in that room. BSC_DecorThemes turns them.}

; What the markers were last told, room by room and doorway by doorway. None, or too short: never told anything, so still open as in the plugin.
Bool[] RoomsOn
Bool[] DoorwaysOn
Bool Late  ; something is to be closed once the player is out
Int Closed ; grows with each room that closes
Int Swept  ; Closed when the last sweep that found nothing more began
Bool Unlit ; the decorations do not know yet that a room opened or closed
Int Run    ; grows with each time the rooms are worked out: an older one, that a saved game may have brought back, stops at its next step

; BSC_HallRoomsRef
BSC_HallRooms Function Get() Global
	Return Game.GetFormFromFile(0x0F039F, BSC_Hall.PluginName()) as BSC_HallRooms
EndFunction

; A new game, and a save that meets this version.
Event OnInit()
	RegisterForSingleUpdate(0.1)
EndEvent

; For whoever hears that a game was loaded: the patches may have changed.
Function Loaded()
	Run += 1
	RegisterForSingleUpdate(0.1)
EndFunction

; Away from whoever asks: this takes a second or two.
Event OnUpdate()
	Settle()
	If IsAttachedHere()
		Sweep() ; a save made in the hall sends no OnCellAttach
	EndIf
EndEvent

Event OnCellAttach()
	Sweep()
EndEvent

Event OnCellDetach()
	Left = True
	If Late
		RegisterForSingleUpdate(0.1)
	EndIf
EndEvent

Bool Function IsAttachedHere()
	Return GetParentCell().IsAttached()
EndFunction

; ---- Which rooms show

; Whether a room shows now, whatever the patches ask for: one that is to close stays until the player is out.
Bool Function IsOn(Int aiRoom)
	Return IsTold(RoomsOn, aiRoom)
EndFunction

; For a room or a doorway that never closes too.
Bool Function IsTold(Bool[] akOn, Int aiIndex)
	If aiIndex < 0 || !akOn || aiIndex >= akOn.Length
		Return True
	EndIf
	Return akOn[aiIndex]
EndFunction

; Puts every marker as the patches want it. Safe to run at any time, as often as wanted.
Function Settle()
	If SKSE.GetVersion() == 0
		Return ; nobody can tell which patches there are: everything stays open
	EndIf
	Run += 1
	Int Mine = Run
	Bool[] Shows = Shown(FindInstalled())
	Form[] AllRooms = Rooms.ToArray()
	Form[] AllDoorways = Doorways.ToArray()
	Form[] Globals = Visited.ToArray()
	If Mine != Run
		Return
	EndIf
	RoomsOn = Grown(RoomsOn, AllRooms.Length)
	DoorwaysOn = Grown(DoorwaysOn, AllDoorways.Length)
	Bool[] Opens = OpenDoorways(Shows, AllDoorways.Length)
	Int Index = Globals.Length
	While Index > 0
		Index -= 1
		(Globals[Index] as GlobalVariable).SetValueInt(Shows[Index] as Int)
	EndWhile

	; A doorway never leads to a room that is not there: it opens after its rooms, and closes before them.
	Late = True
	Turn(AllRooms, RoomsOn, Shows, True, Mine)
	Turn(AllDoorways, DoorwaysOn, Opens, True, Mine)
	Turn(AllDoorways, DoorwaysOn, Opens, False, Mine)
	If Mine == Run && AreAs(DoorwaysOn, Opens)
		Turn(AllRooms, RoomsOn, Shows, False, Mine)
	EndIf
	If Mine != Run
		Return
	EndIf
	Late = !AreAs(DoorwaysOn, Opens) || !AreAs(RoomsOn, Shows)
	If Unlit
		BSC_DecorThemes Themes = BSC_DecorThemes.Get()
		If Themes
			Unlit = False
			Themes.Apply()
		EndIf
	EndIf
EndFunction

; Turns the markers that are not as they should be, on or off. Off, it does nothing while the player is there, and stops as soon as he comes back.
; What a marker is told is written before it is told: a save made in between shows by IsDisabled that it never was.
Function Turn(Form[] akMarkers, Bool[] akTold, Bool[] akWanted, Bool abOn, Int aiRun)
	Cell Hall = GetParentCell()
	Int Index = 0
	While Index < akMarkers.Length
		If akWanted[Index] == abOn
			ObjectReference Marker = akMarkers[Index] as ObjectReference
			If Marker && (akTold[Index] != abOn || Marker.IsDisabled() == abOn)
				If !abOn && Hall.IsAttached() || aiRun != Run
					Return
				EndIf
				akTold[Index] = abOn
				If akTold == RoomsOn
					Unlit = True
					Closed += (!abOn) as Int
				EndIf
				If abOn
					Marker.EnableNoWait()
				Else
					Marker.DisableNoWait()
				EndIf
			EndIf
		EndIf
		Index += 1
	EndWhile
EndFunction

Bool Function AreAs(Bool[] akTold, Bool[] akWanted)
	Int Index = akTold.Length
	While Index > 0
		Index -= 1
		If akTold[Index] != akWanted[Index]
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; The same, with what a new version adds: open, as the plugin starts it.
Bool[] Function Grown(Bool[] akOn, Int aiLength)
	If akOn && akOn.Length == aiLength
		Return akOn
	EndIf
	Bool[] Result = Utility.CreateBoolArray(aiLength)
	Int Index = aiLength
	While Index > 0
		Index -= 1
		Result[Index] = IsTold(akOn, Index)
	EndWhile
	Return Result
EndFunction

Bool[] Function FindInstalled()
	String[] Names = Patches()
	Bool[] Installed = Utility.CreateBoolArray(Names.Length)
	Int Index = Names.Length
	While Index > 0
		Index -= 1
		Installed[Index] = Game.IsPluginInstalled("BetterSkystoneCastle-" + Names[Index] + ".esp")
	EndWhile
	Return Installed
EndFunction

; A room shows when its patch is installed, or when a room behind it shows and has no second way that does.
Bool[] Function Shown(Bool[] akInstalled)
	Int[] Needs = RoomPatches()
	Int[] Parents = RoomParents()
	Int[] Seconds = SecondWays()
	Bool[] Shows = Utility.CreateBoolArray(Parents.Length)
	Int Index = Parents.Length
	While Index > 0
		Index -= 1
		If Needs[Index] >= 0 && akInstalled[Needs[Index]]
			Shows[Index] = True
		EndIf
		Int Before = Parents[Index]
		If Shows[Index] && Before >= 0 && Seconds[Index] < 0
			Shows[Before] = True
		EndIf
	EndWhile
	; Once the others are known: whether the second way shows may hang on a room that comes later.
	Index = Parents.Length
	While Index > 0
		Index -= 1
		If Shows[Index] && Seconds[Index] >= 0 && !Shows[Seconds[Index]]
			Int OnTheWay = Parents[Index]
			While OnTheWay >= 0
				Shows[OnTheWay] = True
				OnTheWay = Parents[OnTheWay]
			EndWhile
		EndIf
	EndWhile
	Return Shows
EndFunction

; A doorway is open when both of its rooms show.
Bool[] Function OpenDoorways(Bool[] akShows, Int aiCount)
	Int[] One = DoorwaysFrom()
	Int[] Other = DoorwaysTo()
	Bool[] Opens = Utility.CreateBoolArray(aiCount)
	Int Index = aiCount
	While Index > 0
		Index -= 1
		Opens[Index] = IsTold(akShows, One[Index]) && IsTold(akShows, Other[Index])
	EndWhile
	Return Opens
EndFunction

; ---- For BSC_DecorThemes: what a layer has in a room shows when the layer does and the room too. Last, once every layer is decided.
Function MarkPairs(Form[] akAll, Bool[] akWanted)
	Form[] AllLayers = Layers.ToArray()
	Form[] AllPairs = Pairs.ToArray()
	Int Room = AllPairs.Length
	While Room > 0
		Room -= 1
		If IsOn(Room) ; the others stay off: nothing has marked them
			Form[] Of = (AllLayers[Room] as FormList).ToArray()
			Form[] Own = (AllPairs[Room] as FormList).ToArray()
			Int Index = Own.Length
			While Index > 0
				Index -= 1
				Int Layer = akAll.Find(Of[Index])
				Int Pair = akAll.Find(Own[Index])
				If Layer >= 0 && Pair >= 0
					akWanted[Pair] = akWanted[Layer]
				EndIf
			EndWhile
		EndIf
	EndWhile
EndFunction

; ---- What is behind a wall comes out: the steps are those of BSC_LastVisit

Function Sweep()
	Int What = Closed
	If What == Swept || SKSE.GetVersion() == 0
		Return
	EndIf
	Done = False
	Begin()
	If Done
		Swept = What ; one that he interrupts starts again at his next visit
	EndIf
EndFunction

Float FromX
Float FromY
Float[] OfRooms
Float[] OfDoorways

Function Greet()
	Laid = 0
	FromX = GetPositionX()
	FromY = GetPositionY()
	OfRooms = RoomPlaces()
	OfDoorways = DoorwayPlaces()
EndFunction

Function Tell()
	If Laid > 0
		Debug.Notification("What I had left in a room of the Collection Hall that is closed now is by the chest, at the entrance.")
	EndIf
EndFunction

; The people first: a follower who waits behind a wall is worth more than a sword.
Function Carry(Cell akRoom, Int aiVisit)
	SendPeople(akRoom, aiVisit)
	Gather(akRoom, aiVisit)
EndFunction

; Between what the former hall and the Display Hall laid there.
Float Function Shift()
	Return 11.0
EndFunction

; In a room that does not show, or in a passage that is a wall.
Bool Function IsInside(ObjectReference akPiece)
	Float X = akPiece.GetPositionX() - FromX
	Float Y = akPiece.GetPositionY() - FromY
	Int Index = RoomsOn.Length
	While Index > 0
		Index -= 1
		If !RoomsOn[Index] && IsWithin(OfRooms, Index * 5, X, Y, True)
			Return True
		EndIf
	EndWhile
	Index = DoorwaysOn.Length
	While Index > 0
		Index -= 1
		If !DoorwaysOn[Index] && IsWithin(OfDoorways, Index * 4, X, Y, False)
			Return True
		EndIf
	EndWhile
	Return False
EndFunction

Bool Function IsWithin(Float[] akPlaces, Int aiAt, Float afX, Float afY, Bool abCut)
	Float East = Math.Abs(afX - akPlaces[aiAt])
	Float North = Math.Abs(afY - akPlaces[aiAt + 1])
	Return East <= akPlaces[aiAt + 2] && North <= akPlaces[aiAt + 3] && (!abCut || East + North <= akPlaces[aiAt + 4])
EndFunction

; ---- The tables, from tools/works/layouts/hallrooms.json, in its order: a test compares them. In functions, for a save would keep the values of a property.

; What follows BetterSkystoneCastle- in the names of the patches that have a room.
String[] Function Patches()
	String[] All = new String[9]
	All[0] = "UniqueTreasures"
	All[1] = "HearthfireDolls"
	All[2] = "MoreColorfulCollectibles"
	All[3] = "LovecraftBooks"
	All[4] = "WorldOfDucky"
	All[5] = "GoldenEggs"
	All[6] = "BadGremlins"
	All[7] = "StolenGoods"
	All[8] = "DemonSkulls"
	Return All
EndFunction

; The patch of each room, in Patches. -1: it only leads to others.
Int[] Function RoomPatches()
	Int[] All = new Int[13]
	All[0] = 0 ; banquet
	All[1] = 0 ; treasury
	All[2] = 1 ; west
	All[3] = 2 ; east
	All[4] = 3 ; northwest
	All[5] = 2 ; northeast
	All[6] = 4 ; southwest
	All[7] = 5 ; southeast
	All[8] = -1 ; connecting
	All[9] = 6 ; gremlinsJars
	All[10] = 6 ; gremlinsFish
	All[11] = 7 ; stolenGoods
	All[12] = 8 ; skullTower
	Return All
EndFunction

; The room that one comes through, always before it in the list. -1: one that never closes.
Int[] Function RoomParents()
	Int[] All = new Int[13]
	All[0] = -1 ; banquet
	All[1] = 0 ; treasury
	All[2] = -1 ; west
	All[3] = -1 ; east
	All[4] = 2 ; northwest
	All[5] = 3 ; northeast
	All[6] = 2 ; southwest
	All[7] = 3 ; southeast
	All[8] = -1 ; connecting
	All[9] = 8 ; gremlinsJars
	All[10] = 8 ; gremlinsFish
	All[11] = 8 ; stolenGoods
	All[12] = 8 ; skullTower
	Return All
EndFunction

; Another room that leads there: when that one shows, the room does not need the one before it. -1: none.
Int[] Function SecondWays()
	Int[] All = new Int[13]
	All[0] = -1 ; banquet
	All[1] = -1 ; treasury
	All[2] = -1 ; west
	All[3] = -1 ; east
	All[4] = 0 ; northwest
	All[5] = -1 ; northeast
	All[6] = -1 ; southwest
	All[7] = -1 ; southeast
	All[8] = -1 ; connecting
	All[9] = -1 ; gremlinsJars
	All[10] = -1 ; gremlinsFish
	All[11] = -1 ; stolenGoods
	All[12] = -1 ; skullTower
	Return All
EndFunction

; The two rooms of each doorway. -1: one that never closes.
Int[] Function DoorwaysFrom()
	Int[] All = new Int[15]
	All[0] = -1 ; courtBanquet
	All[1] = -1 ; courtEast
	All[2] = -1 ; courtWest
	All[3] = 0 ; banquetTreasury
	All[4] = 0 ; banquetEast
	All[5] = 0 ; banquetWest
	All[6] = 2 ; westNorth
	All[7] = 2 ; westSouth
	All[8] = 3 ; eastNorth
	All[9] = 3 ; eastSouth
	All[10] = -1 ; exhibitionWest
	All[11] = 8 ; connectingJars
	All[12] = 8 ; connectingFish
	All[13] = 8 ; connectingStolen
	All[14] = 8 ; connectingTower
	Return All
EndFunction

; See DoorwaysFrom.
Int[] Function DoorwaysTo()
	Int[] All = new Int[15]
	All[0] = 0
	All[1] = 3
	All[2] = 2
	All[3] = 1
	All[4] = 5
	All[5] = 4
	All[6] = 4
	All[7] = 6
	All[8] = 5
	All[9] = 7
	All[10] = 8
	All[11] = 9
	All[12] = 10
	All[13] = 11
	All[14] = 12
	Return All
EndFunction

; Where each room is, from this reference: its middle, half of each side, and the most that the distances from the middle along both add up to, for its corners are cut.
Float[] Function RoomPlaces()
	Float[] All = new Float[65]
	All[0] = 0.0 ; banquet
	All[1] = 1622.0
	All[2] = 640.0
	All[3] = 640.0
	All[4] = 905.1
	All[5] = 0.0 ; treasury
	All[6] = 3176.0
	All[7] = 700.0
	All[8] = 700.0
	All[9] = 989.9
	All[10] = -1745.7 ; west
	All[11] = 0.0
	All[12] = 763.7
	All[13] = 540.0
	All[14] = 987.4
	All[15] = 1745.7 ; east
	All[16] = 0.0
	All[17] = 763.7
	All[18] = 540.0
	All[19] = 987.4
	All[20] = -1522.0 ; northwest
	All[21] = 1622.0
	All[22] = 570.0
	All[23] = 570.0
	All[24] = 806.1
	All[25] = 1522.0 ; northeast
	All[26] = 1622.0
	All[27] = 570.0
	All[28] = 570.0
	All[29] = 806.1
	All[30] = -1522.0 ; southwest
	All[31] = -1250.8
	All[32] = 560.0
	All[33] = 560.0
	All[34] = 792.0
	All[35] = 1522.0 ; southeast
	All[36] = -1250.8
	All[37] = 560.0
	All[38] = 560.0
	All[39] = 792.0
	All[40] = -2144.0 ; connecting
	All[41] = -2245.0
	All[42] = 1193.0
	All[43] = 210.0
	All[44] = 1403.0
	All[45] = -1645.0 ; gremlinsJars
	All[46] = -3171.0
	All[47] = 560.0
	All[48] = 560.0
	All[49] = 792.0
	All[50] = -3005.0 ; gremlinsFish
	All[51] = -3171.0
	All[52] = 560.0
	All[53] = 560.0
	All[54] = 792.0
	All[55] = -3005.0 ; stolenGoods
	All[56] = -1319.0
	All[57] = 560.0
	All[58] = 560.0
	All[59] = 792.0
	All[60] = -4232.0 ; skullTower
	All[61] = -2245.0
	All[62] = 700.0
	All[63] = 700.0
	All[64] = 989.9
	Return All
EndFunction

; The passage of each doorway, from this reference: its middle and half of each side.
Float[] Function DoorwayPlaces()
	Float[] All = new Float[60]
	All[0] = 0.0 ; courtBanquet
	All[1] = 875.0
	All[2] = 118.0
	All[3] = 107.0
	All[4] = 875.0 ; courtEast
	All[5] = 0.0
	All[6] = 107.0
	All[7] = 118.0
	All[8] = -875.0 ; courtWest
	All[9] = 0.0
	All[10] = 107.0
	All[11] = 118.0
	All[12] = 0.0 ; banquetTreasury
	All[13] = 2369.0
	All[14] = 98.5
	All[15] = 107.0
	All[16] = 796.0 ; banquetEast
	All[17] = 1622.0
	All[18] = 156.0
	All[19] = 83.0
	All[20] = -796.0 ; banquetWest
	All[21] = 1622.0
	All[22] = 156.0
	All[23] = 83.0
	All[24] = -1522.0 ; westNorth
	All[25] = 796.0
	All[26] = 83.0
	All[27] = 256.0
	All[28] = -1522.0 ; westSouth
	All[29] = -615.4
	All[30] = 83.0
	All[31] = 75.4
	All[32] = 1522.0 ; eastNorth
	All[33] = 796.0
	All[34] = 83.0
	All[35] = 256.0
	All[36] = 1522.0 ; eastSouth
	All[37] = -615.4
	All[38] = 83.0
	All[39] = 75.4
	All[40] = -864.0 ; exhibitionWest
	All[41] = -2245.0
	All[42] = 87.0
	All[43] = 96.0
	All[44] = -1645.0 ; connectingJars
	All[45] = -2533.0
	All[46] = 86.0
	All[47] = 78.0
	All[48] = -3005.0 ; connectingFish
	All[49] = -2533.0
	All[50] = 86.0
	All[51] = 78.0
	All[52] = -3005.0 ; connectingStolen
	All[53] = -1957.0
	All[54] = 86.0
	All[55] = 78.0
	All[56] = -3434.5 ; connectingTower
	All[57] = -2245.0
	All[58] = 97.5
	All[59] = 107.5
	Return All
EndFunction
