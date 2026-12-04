scoreboard players set #kgvl kgvl.flow_1U 0
scoreboard players operation #kgvl kgvl.flow_1A = #kgvl kgvl.flow_A
execute if function flow_main:1w run scoreboard players add #kgvl kgvl.flow_1U 1
scoreboard players operation #kgvl kgvl.flow_1A = #kgvl kgvl.flow_A
scoreboard players remove #kgvl kgvl.flow_1A 3
function flow_main:2a
scoreboard players operation #kgvl kgvl.flow_1A = #kgvl kgvl.flow_A
scoreboard players add #kgvl kgvl.flow_1A 2
execute store result score #kgvl kgvl.flow_1V run function flow_main:1w
execute if score #kgvl kgvl.flow_1V matches 1 run scoreboard players add #kgvl kgvl.flow_1U 100
scoreboard players operation #kgvl kgvl.flow_1W = #kgvl kgvl.flow_A
function flow_main:2b
scoreboard players operation #kgvl kgvl.flow_1X = #kgvl kgvl.flow_1U
scoreboard players set #kgvl kgvl.flow_1Y 0
execute if score #kgvl kgvl.flow_1V matches 1 run scoreboard players set #kgvl kgvl.flow_1Y 1
return run scoreboard players operation #kgvl kgvl.flow_1X += #kgvl kgvl.flow_1Y
