scoreboard players operation #kgvl kgvl.flow_O = #kgvl kgvl.flow_1
scoreboard players remove #kgvl kgvl.flow_O 1000
scoreboard players operation #kgvl kgvl.flow_P = #kgvl kgvl.flow_O
return run scoreboard players operation #kgvl kgvl.flow_P += #kgvl kgvl.flow_L
