DELETE FROM document_chunk_embeddings
WHERE "SourceFileName" LIKE 'rag-test-%';

INSERT INTO document_chunk_embeddings
(
    "Id",
    "DocumentChunkId",
    "Content",
    "SourceFileName",
    "Embedding",
    "CreatedAt"
)
SELECT
    gen_random_uuid(),
    gen_random_uuid(),
    v.content,
    v.file_name,
    (
        ARRAY[v.first_value] ||
        array_fill(0::real, ARRAY[1023])
        )::vector(1024),
    NOW()
FROM (
         VALUES
             (
                 '如何查询订单状态？可以通过订单编号查询订单当前状态。',
                 'rag-test-order.txt',
                 1.0::real
             ),
             (
                 '订单支付失败时，可以检查支付状态并重新发起支付。',
                 'rag-test-payment.txt',
                 0.9::real
             ),
             (
                 '如何配置 Redis 缓存？可以使用分布式缓存提高系统性能。',
                 'rag-test-redis.txt',
                 0.7::real
             )
     ) AS v(content, file_name, first_value);