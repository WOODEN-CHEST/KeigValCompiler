scoreboard players set #kgvl kgvl.flow_1o 0
execute store success score #kgvl kgvl.flow_1p if score #kgvl kgvl.flow_m matches 1..
execute if score #kgvl kgvl.flow_1p matches 1 run function flow_main:1m
scoreboard players operation #kgvl kgvl.flow_1q = #kgvl kgvl.flow_1p
execute store success score #kgvl kgvl.flow_1p if score #kgvl kgvl.flow_m matches ..-1
execute unless score #kgvl kgvl.flow_1p matches 1 run function flow_main:1n
scoreboard players operation #kgvl kgvl.flow_1r = #kgvl kgvl.flow_1p
scoreboard players operation #kgvl kgvl.flow_1s = #kgvl kgvl.flow_m
execute store result score #kgvl kgvl.flow_1p run function flow_main:1w
execute if score #kgvl kgvl.flow_1p matches 1 run function flow_main:1p
scoreboard players operation #kgvl kgvl.flow_1t = #kgvl kgvl.flow_1p
function flow_main:1q
execute if score #kgvl kgvl.flow_1q matches 1 run scoreboard players add #kgvl kgvl.flow_1o 100
execute if score #kgvl kgvl.flow_1r matches 1 run scoreboard players add #kgvl kgvl.flow_1o 1000
function flow_main:1s
return run scoreboard players get #kgvl kgvl.flow_1o
