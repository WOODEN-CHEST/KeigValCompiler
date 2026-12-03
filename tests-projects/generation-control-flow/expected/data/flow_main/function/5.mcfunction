scoreboard players operation #kgvl kgvl.flow_G = #kgvl kgvl.flow_0
scoreboard players remove #kgvl kgvl.flow_G 1000
scoreboard players operation #kgvl kgvl.flow_H = #kgvl kgvl.flow_G
return run scoreboard players operation #kgvl kgvl.flow_H += #kgvl kgvl.flow_D
