ScriptName BSC_GlassPiece Extends ObjectReference
{A piece shown as glass, with the templates of its own room. BSC_CollectionSpot does the same for the empty places of the Collection
Hall; it does not extend this script, because saves already hold its state.}

ObjectReference Property Plain Auto
{Reference of BSC_PlainTemplate in the room of the piece, always enabled.}
ObjectReference Property Glass Auto
{Reference of BSC_GlassTemplate in the room of the piece, always enabled.}
String[] Property HiddenShapes Auto
{Shapes of the mesh that cannot turn to glass (flames, glows): hidden.}

; Number of times the 3D was loaded, and whether a pass of Prepare runs, and has been asked for again.
Int Loads
Bool Preparing
Bool Asked

Event OnLoad()
	Loads += 1
	Prepare()
EndEvent

; OnLoad may not fire again when the player comes back to a cell still held in memory.
Event OnCellAttach()
	Prepare()
EndEvent

; One pass at a time, as BSC_CollectionSpot.Prepare.
Function Prepare()
	Asked = True
	If Preparing
		Return
	EndIf
	Preparing = True
	Int Glazed = -1
	While Asked
		Asked = False
		Int Load = Loads
		If Glazed != Load && BSC_Glass.GlazeWith(Self, Plain, Glass)
			HideShapes()
			Glazed = Load
		EndIf
	EndWhile
	Preparing = False
EndFunction

Function HideShapes()
	Int Index = HiddenShapes.Length
	While Index > 0
		Index -= 1
		BSC_Glass.Hide(Self, HiddenShapes[Index])
	EndWhile
EndFunction
