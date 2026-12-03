scoreboard players set #kgvl kgvl.fibonacci_0 0
scoreboard players set #kgvl kgvl.fibonacci_1 0
function fibonacci_main:2
execute if score #kgvl kgvl.fibonacci_0 matches 0 run return run tellraw @a "Fib: the recursive and the loop versions agree from 0 to 15"
tellraw @a "Fib: the recursive and the loop versions differ"
