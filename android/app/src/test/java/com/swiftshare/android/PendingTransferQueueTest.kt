package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PendingTransferQueueTest {
    @Test
    fun onlyAcknowledgedHeadItemsAreRemoved() {
        val queue = PendingTransferQueue<String>()
        queue.replace(listOf("one.bin", "two.bin", "three.bin"))
        assertFalse(queue.acknowledge("two.bin"))
        assertEquals(listOf("one.bin", "two.bin", "three.bin"), queue.snapshot())
        assertTrue(queue.acknowledge("one.bin"))
        assertEquals(listOf("two.bin", "three.bin"), queue.snapshot())
        assertTrue(queue.acknowledge("two.bin"))
        assertEquals(listOf("three.bin"), queue.snapshot())
    }

    @Test
    fun replacingQueueSupportsExplicitResumeFromUnacknowledgedItems() {
        val queue = PendingTransferQueue<String>()
        queue.replace(listOf("one.bin", "two.bin", "three.bin"))
        assertTrue(queue.acknowledge("one.bin"))
        assertTrue(queue.acknowledge("two.bin"))
        queue.replace(queue.snapshot())
        assertEquals(listOf("three.bin"), queue.snapshot())
        assertTrue(queue.isNotEmpty)
        assertFalse(queue.isEmpty)
    }

    @Test
    fun repeatedItemsAreAcknowledgedInOrder() {
        val queue = PendingTransferQueue<String>()
        queue.replace(listOf("same.bin", "same.bin"))
        assertTrue(queue.acknowledge("same.bin"))
        assertEquals(listOf("same.bin"), queue.snapshot())
        assertTrue(queue.acknowledge("same.bin"))
        assertFalse(queue.acknowledge("same.bin"))
        assertTrue(queue.isEmpty)
    }
}
