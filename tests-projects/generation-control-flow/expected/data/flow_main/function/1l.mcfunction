scoreboard players set #kgvl kgvl.flow_1w 0
execute store success score #kgvl kgvl.flow_1x if score #kgvl kgvl.flow_n matches 1..
execute if score #kgvl kgvl.flow_1x matches 1 run function flow_main:1m
scoreboard players operation #kgvl kgvl.flow_1y = #kgvl kgvl.flow_1x
execute store success score #kgvl kgvl.flow_1x if score #kgvl kgvl.flow_n matches ..-1
execute unless score #kgvl kgvl.flow_1x matches 1 run function flow_main:1n
scoreboard players operation #kgvl kgvl.flow_1z = #kgvl kgvl.flow_1x
scoreboard players operation #kgvl kgvl.flow_1A = #kgvl kgvl.flow_n
execute store result score #kgvl kgvl.flow_1x run function flow_main:1w
execute if score #kgvl kgvl.flow_1x matches 1 run function flow_main:1p
scoreboard players operation #kgvl kgvl.flow_1B = #kgvl kgvl.flow_1x
function flow_main:1q
execute if score #kgvl kgvl.flow_1y matches 1 run scoreboard players add #kgvl kgvl.flow_1w 100
execute if score #kgvl kgvl.flow_1z matches 1 run scoreboard players add #kgvl kgvl.flow_1w 1000
function flow_main:1s
return run scoreboard players get #kgvl kgvl.flow_1w
