execute if data storage messages:main {Stopped:"452c8d14c460bf93"} run return 0
function messages_main:9 with storage messages:main
data remove storage messages:main SavedMaxSequenceLength
execute if score #kgvl kgvl.messages_i matches 0 run function messages_main:7
function messages_main:8
