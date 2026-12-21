ScriptName BSC_Adventurer Extends BSC_Person
{An adventurer: waits for a contract in the Company Hall, then follows the player when asked, or goes on expeditions with the others.}

Bool Property IsAway = False Auto Hidden
{On an expedition.}

; Their quarters are the Company Hall, where they wait for a contract.
Bool Function IsAround()
	Return !IsAway && Quarters.IsOwned()
EndFunction

Bool Function IsAvailable()
	Return IsOwned() && !IsAway && !Who.IsPlayerTeammate()
EndFunction

Function SetAway(Bool abAway)
	IsAway = abAway
	Apply()
EndFunction

Function StartOver()
	Parent.StartOver()
	IsAway = False
EndFunction
