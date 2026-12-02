<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:for-each select="library/book"><xsl:sort select="title"/><xsl:value-of select="concat(title,'&#10;')"/></xsl:for-each>
<xsl:for-each select="library/book"><xsl:sort select="title" case-order="upper-first"/><xsl:value-of select="concat(title,'&#10;')"/></xsl:for-each></xsl:template>
</xsl:stylesheet>
