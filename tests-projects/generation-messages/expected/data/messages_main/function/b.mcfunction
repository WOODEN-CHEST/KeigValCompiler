execute if data storage messages:main {Stopped:"5d5d43c11ccfe362"} run return 0
function messages_main:e with storage messages:main
data remove storage messages:main SavedMaxSequenceLength
execute if score #kgvl kgvl.messages_0 matches 0 run function messages_main:c
function messages_main:d
