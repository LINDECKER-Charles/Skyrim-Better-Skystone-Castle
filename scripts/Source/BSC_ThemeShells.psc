ScriptName BSC_ThemeShells Extends ObjectReference
{The walls, floors and ceilings that the themes dress again. It holds data and answers questions: BSC_DecorThemes alone turns the markers on and
off, and asks here whether what must carry the player is there before it takes anything away.
A reference of its own, looked up by FormID: a save made before it existed gives its properties the values of the plugin.}

FormList Property Markers Auto
{Every shell marker: the castle's own walls in each zone, which start on, and the copies of each theme.}
FormList Property Witnesses Auto
{Entry n is the list of some persistent pieces that follow marker n, far from one another: when they stand, so does the rest.}
FormList Property Zones Auto
{Entry n is the marker of the castle's own walls in the zone of marker n: shells that share one take each other's place, and their lists of
witnesses go together, piece by piece.}
FormList Property Outside Auto
{Those of Zones that stand under the sky, in World.}
WorldSpace Property World Auto
GlobalVariable Property WhenAway Auto
{0: the walls change at once, around the player too. 1: they wait until he has left every room that changes.}
Float Property Patience = 12.0 AutoReadOnly
{Seconds after which walls that are not there yet are given up for now: the former ones then stay.}
Float Property Settle = 1.0 AutoReadOnly
{Seconds left to the other pieces once the witnesses stand.}
Float Property Reach = 32000.0 AutoReadOnly
{Outside, a player farther than this from the castle has none of its cells around him, whatever his uGridsToLoad up to 7.}
Float Property CastleX = -12288.0 AutoReadOnly
Float Property CastleY = -24576.0 AutoReadOnly
{The corner that the four cells of the castle share, in World. Not measured from a wall: one that has just been turned on may not tell yet.}
Float Property Later = 5.0 AutoReadOnly
{Seconds before a change that had to wait is tried again.}

; BSC_ThemeShellsRef: the literal is checked against the plugin by the audit and check-repo.
BSC_ThemeShells Function Get() Global
	Return Game.GetFormFromFile(0x0F0013, BSC_Hall.PluginName()) as BSC_ThemeShells
EndFunction

; For each marker of akAll, its place in Markers, or -1 when it is no shell.
Int[] Function Numbers(Form[] akAll)
	Int[] Result = Utility.CreateIntArray(akAll.Length, -1)
	Int Index = Markers.GetSize()
	While Index > 0
		Index -= 1
		Int At = akAll.Find(Markers.GetAt(Index))
		If At >= 0
			Result[At] = Index
		EndIf
	EndWhile
	Return Result
EndFunction

Bool Function IsOutside(Int aiShell)
	Return Outside && Zones && Outside.HasForm(Zones.GetAt(aiShell))
EndFunction

; True when the game has built the room of this shell around the player, or when he is outside, near enough to stand on its walls. The parent
; cell of a persistent piece of the world tells nothing: hence the distance.
Bool Function IsNear(Int aiShell)
	If IsOutside(aiShell)
		ObjectReference Walker = Game.GetPlayer()
		Return Walker.GetWorldSpace() == World && Math.Abs(Walker.GetPositionX() - CastleX) < Reach && Math.Abs(Walker.GetPositionY() - CastleY) < Reach
	EndIf
	FormList Pieces = Witnesses.GetAt(aiShell) as FormList
	If !Pieces || Pieces.GetSize() == 0
		Return False
	EndIf
	ObjectReference Piece = Pieces.GetAt(0) as ObjectReference
	Cell Room
	If Piece
		Room = Piece.GetParentCell()
	EndIf
	Return Room && Room.IsAttached()
EndFunction

; akFormers: the witnesses of every shell that goes when this one takes its place. Inside, every witness must have its model. Outside, only some
; cells of the castle may be around the player: a piece is missed only when a former one, on the same spot, has its model.
Bool Function Stands(Int aiShell, Form[] akFormers)
	Bool Compared = IsOutside(aiShell)
	If Compared && akFormers.Length == 0
		Return True ; nothing goes away there
	EndIf
	FormList Pieces = Witnesses.GetAt(aiShell) as FormList
	Int Index = Pieces.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Piece = Pieces.GetAt(Index) as ObjectReference
		If (!Piece || !Piece.Is3DLoaded()) && (!Compared || AnyStands(akFormers, Index))
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; True when one of these lists of witnesses has its model at aiAt. A list that lacks the piece counts as well: nobody knows.
Bool Function AnyStands(Form[] akLists, Int aiAt)
	Int Index = akLists.Length
	While Index > 0
		Index -= 1
		ObjectReference Piece = (akLists[Index] as FormList).GetAt(aiAt) as ObjectReference
		If !Piece || Piece.Is3DLoaded()
			Return True
		EndIf
	EndWhile
	Return False
EndFunction

; The witnesses of every shell that goes when the one at aiAt takes its place. More than one after a change that timed out: the walls of before
; and those that never came all still stand, and only some of them carry the player.
Form[] Function Formers(Int[] aiNumbers, Bool[] akWas, Bool[] akWanted, Int aiAt)
	Form Zone = Zones.GetAt(aiNumbers[aiAt])
	Int[] Found = Utility.CreateIntArray(aiNumbers.Length)
	Int Count = 0
	Int Index = aiNumbers.Length
	While Index > 0
		Index -= 1
		If aiNumbers[Index] >= 0 && akWas[Index] && !akWanted[Index] && Zones.GetAt(aiNumbers[Index]) == Zone
			Found[Count] = aiNumbers[Index]
			Count += 1
		EndIf
	EndWhile
	Form[] Result = Utility.CreateFormArray(Count)
	While Count > 0
		Count -= 1
		Result[Count] = Witnesses.GetAt(Found[Count])
	EndWhile
	Return Result
EndFunction

; akSign may be None. Waits until every shell wanted on stands wherever the player could walk on it. False when one still does not after Patience.
Bool Function WaitFor(Int[] aiNumbers, Bool[] akWas, Bool[] akWanted, BSC_Progress akSign)
	Float Waited = 0.0
	Bool Near = False
	Int Index = aiNumbers.Length
	While Index > 0
		Index -= 1
		If aiNumbers[Index] >= 0 && akWanted[Index] && IsNear(aiNumbers[Index])
			Near = True
			Form[] Going = Formers(aiNumbers, akWas, akWanted, Index)
			While !Stands(aiNumbers[Index], Going)
				If Waited >= Patience
					Return False
				EndIf
				Utility.Wait(0.5)
				Waited += 0.5
				If akSign
					akSign.Step(0) ; still at work: a silent caller loses its sign after 12 seconds
				EndIf
			EndWhile
		EndIf
	EndWhile
	If Near
		Utility.Wait(Settle)
	EndIf
	Return True
EndFunction
