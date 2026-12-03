scoreboard players set #kgvl kgvl.flow_1m 0
execute store success score #kgvl kgvl.flow_1n if score #kgvl kgvl.flow_m matches 1..
execute if score #kgvl kgvl.flow_1n matches 1 run function flow_main:1p
scoreboard players operation #kgvl kgvl.flow_1o = #kgvl kgvl.flow_1n
execute store success score #kgvl kgvl.flow_1n if score #kgvl kgvl.flow_m matches ..-1
execute unless score #kgvl kgvl.flow_1n matches 1 run function flow_main:1q
scoreboard players operation #kgvl kgvl.flow_1p = #kgvl kgvl.flow_1n
scoreboard players operation #kgvl kgvl.flow_1q = #kgvl kgvl.flow_m
execute store result score #kgvl kgvl.flow_1n run function flow_main:1z
execute if score #kgvl kgvl.flow_1n matches 1 run function flow_main:1s
scoreboard players operation #kgvl kgvl.flow_1r = #kgvl kgvl.flow_1n
function flow_main:1t
execute if score #kgvl kgvl.flow_1o matches 1 run scoreboard players add #kgvl kgvl.flow_1m 100
execute if score #kgvl kgvl.flow_1p matches 1 run scoreboard players add #kgvl kgvl.flow_1m 1000
function flow_main:1v
return run scoreboard players get #kgvl kgvl.flow_1m
