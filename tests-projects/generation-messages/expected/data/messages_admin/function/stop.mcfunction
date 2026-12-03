function messages_main:a
data modify storage messages:main Stopped set value "452c8d14c460bf93"
data modify storage messages:main StoppedBy set value "stop"
say messages: stopped. It stays stopped until "function messages_admin:resume" runs.
