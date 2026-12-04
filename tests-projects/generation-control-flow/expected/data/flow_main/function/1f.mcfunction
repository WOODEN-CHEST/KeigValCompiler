scoreboard players operation #kgvl kgvl.flow_1o = #kgvl kgvl.flow_l
execute if score #kgvl kgvl.flow_k > #kgvl kgvl.flow_l run scoreboard players operation #kgvl kgvl.flow_1o = #kgvl kgvl.flow_k
execute store success score #kgvl kgvl.flow_1p if score #kgvl kgvl.flow_l matches ..-1
execute if score #kgvl kgvl.flow_k matches 0 store success score #kgvl kgvl.flow_1p if score #kgvl kgvl.flow_l matches 1..
function flow_main:1g
function flow_main:1h
function flow_main:1j
scoreboard players operation #kgvl kgvl.flow_1q *= #kgvl kgvl.flow_11
scoreboard players operation #kgvl kgvl.flow_1r = #kgvl kgvl.flow_1s
scoreboard players operation #kgvl kgvl.flow_1r *= #kgvl kgvl.flow_M
scoreboard players operation #kgvl kgvl.flow_1q += #kgvl kgvl.flow_1r
return run scoreboard players operation #kgvl kgvl.flow_1q += #kgvl kgvl.flow_1t
