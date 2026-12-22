ScriptName BSC_HiddenShapes Extends ObjectReference
{What cannot turn to glass in the casts of one collection: entry N of Shapes is hidden in the casts of entry N of Casts. The marker of
the collection's chest is linked to it. A save keeps the lists it first met: to change them, link the marker to a new reference.}

Form[] Property Casts Auto
{Bases of the empty places. One that has several shapes to hide is listed as many times.}
String[] Property Shapes Auto
{Name of a shape, or of a node with all that it holds.}

Function HideIn(ObjectReference akCast)
	Form Base = akCast.GetBaseObject()
	Int Index = Casts.Find(Base)
	While Index >= 0
		BSC_Glass.Hide(akCast, Shapes[Index])
		Index += 1
		If Index < Casts.Length
			Index = Casts.Find(Base, Index)
		Else
			Index = -1
		EndIf
	EndWhile
EndFunction
