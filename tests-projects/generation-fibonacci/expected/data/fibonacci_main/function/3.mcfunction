execute if score #kgvl kgvl.fibonacci_2 matches ..1 run return run scoreboard players get #kgvl kgvl.fibonacci_2
data modify storage fibonacci:main Stack append value {}
execute store result storage fibonacci:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.fibonacci_2
scoreboard players remove #kgvl kgvl.fibonacci_2 1
execute store result score #kgvl kgvl.fibonacci_6 run function fibonacci_main:3
execute store result score #kgvl kgvl.fibonacci_2 run data get storage fibonacci:main Stack[-1].0
execute store result storage fibonacci:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.fibonacci_6
scoreboard players remove #kgvl kgvl.fibonacci_2 2
execute store result score #kgvl kgvl.fibonacci_7 run function fibonacci_main:3
execute store result score #kgvl kgvl.fibonacci_6 run data get storage fibonacci:main Stack[-1].1
data remove storage fibonacci:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.fibonacci_6 += #kgvl kgvl.fibonacci_7
