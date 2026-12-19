package com.swiftshare.android

/** Main-thread-confined queue that removes only receiver-acknowledged head items. */
internal class PendingTransferQueue<T> {
    private val pending = ArrayList<T>()
    val isEmpty: Boolean get() = pending.isEmpty()
    val isNotEmpty: Boolean get() = pending.isNotEmpty()

    fun replace(items: Iterable<T>) {
        pending.clear()
        pending.addAll(items)
    }

    fun snapshot(): List<T> = pending.toList()

    fun acknowledge(item: T): Boolean {
        if (pending.firstOrNull() != item) return false
        pending.removeAt(0)
        return true
    }

    fun clear() = pending.clear()
}
