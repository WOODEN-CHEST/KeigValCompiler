execute if data storage recursion:main {Stopped:"d45a37eff2f1c411"} run tellraw @s ["","recursion: stopped by ",{storage:"recursion:main",nbt:"StoppedBy",interpret:true},", build ","d45a37eff2f1c411"]
execute if data storage recursion:main {Stopped:"d45a37eff2f1c411"} run return 2
tellraw @s ["","recursion: ended, build ","d45a37eff2f1c411"]
return 0
