#!/bin/bash
set -euo pipefail

: "${S3_BUCKET_DOCUMENTOS_PYME:?Falta el nombre del bucket de documentos PYME}"
: "${S3_BUCKET_IMAGENES_PRODUCTOS:?Falta el nombre del bucket de imágenes de productos}"

if [[ "$S3_BUCKET_DOCUMENTOS_PYME" == "$S3_BUCKET_IMAGENES_PRODUCTOS" ]]; then
  echo "Los documentos PYME y las imágenes requieren buckets distintos." >&2
  exit 1
fi

buckets_existentes=$(awslocal s3api list-buckets --query 'Buckets[].Name' --output text | tr '\t' '\n')

for bucket in "$S3_BUCKET_DOCUMENTOS_PYME" "$S3_BUCKET_IMAGENES_PRODUCTOS"; do
  if ! grep -Fxq -- "$bucket" <<< "$buckets_existentes"; then
    awslocal s3api create-bucket --bucket "$bucket"
  fi

  awslocal s3api put-public-access-block --bucket "$bucket" --public-access-block-configuration 'BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true'
done
