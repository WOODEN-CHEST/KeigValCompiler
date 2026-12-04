schedule clear fibonacci_main:0
schedule clear fibonacci_main:7
schedule clear fibonacci_main:8
schedule clear fibonacci_main:9
schedule clear fibonacci_main:e
schedule clear fibonacci_main:f
schedule clear fibonacci_main:g
execute unless data storage fibonacci:main SavedMaxSequenceLength store result storage fibonacci:main SavedMaxSequenceLength int 1 run gamerule max_command_sequence_length
scoreboard objectives add kgvl.fibonacci_c dummy
execute store result score #kgvl kgvl.fibonacci_c run gamerule max_command_sequence_length
execute if score #kgvl kgvl.fibonacci_c matches ..21 run gamerule max_command_sequence_length 22
scoreboard objectives remove kgvl.fibonacci_c
