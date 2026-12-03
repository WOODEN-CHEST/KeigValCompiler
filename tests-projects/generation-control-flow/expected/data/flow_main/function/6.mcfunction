scoreboard players operation #kgvl kgvl.flow_E = #kgvl kgvl.flow_0
scoreboard players remove #kgvl kgvl.flow_E 1000
scoreboard players operation #kgvl kgvl.flow_F = #kgvl kgvl.flow_E
return run scoreboard players operation #kgvl kgvl.flow_F += #kgvl kgvl.flow_B
