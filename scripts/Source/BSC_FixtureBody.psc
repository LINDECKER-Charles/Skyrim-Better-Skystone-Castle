ScriptName BSC_FixtureBody Extends Actor
{BSC_Fixture for a mannequin, which the game counts among people.}

Event OnCellAttach()
	BSC_Fixture.GoBack(Self)
EndEvent

Event OnLoad()
	BSC_Fixture.GoBack(Self)
EndEvent
